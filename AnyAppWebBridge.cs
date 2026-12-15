using System.IO;
using System.Collections.Concurrent;
using System.Net;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace TheSingularityWorkshop.AnyApp;

/// <summary>
/// Local presentation bridge between WebApp and AnyApp.
///
/// HTTP state/command requests remain compatible with the Workshop browser
/// manifestation, while privileged requests require a per-launch token and
/// an allowed browser Origin. WebSocket sessions use the same boundary.
/// </summary>
public sealed class AnyAppWebBridge : IDisposable
{
    public const int ProtocolVersion = 1;
    internal const int MaxCommandBodyBytes = 64 * 1024;

    private readonly object _gate = new();
    private readonly ConcurrentDictionary<Guid, WebSocket> _clients = new();
    private readonly SemaphoreSlim _creativeRequestSlots = new(2, 2);
    private static readonly JsonSerializerOptions CreativeRequestJsonOptions = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
    };
    private static readonly JsonSerializerOptions ResponseJsonOptions = new(JsonSerializerDefaults.Web);
    private HttpListener? _listener;
    private CancellationTokenSource? _shutdown;
    private string? _launchToken;
    private string _state = "starting";
    private bool _hubVisible;
    private bool _splitMoniker;
    private string _browserHalf = "left";
    private int _generation;
    private AnyAppCreativeModelHost? _creativeModelHost;

    public event Action<string>? CommandReceived;

    /// <summary>Registers the host-configured creative service. A null service keeps the route unavailable.</summary>
    public void ConfigureCreativeModelHost(AnyAppCreativeModelHost? host)
    {
        var previous = _creativeModelHost;
        _creativeModelHost = host;
        if (!ReferenceEquals(previous, host))
            previous?.Dispose();
    }

    public Uri Endpoint { get; private set; } = new("http://127.0.0.1:48156/");

    public bool SplitMoniker
    {
        get { lock (_gate) return _splitMoniker; }
    }

    public string BrowserHalf
    {
        get { lock (_gate) return _browserHalf; }
    }

    public string DesktopHalf
    {
        get
        {
            lock (_gate)
                return _browserHalf.Equals("left", StringComparison.OrdinalIgnoreCase)
                    ? "right"
                    : "left";
        }
    }

    public void SetLaunchToken(string? launchToken)
    {
        if (string.IsNullOrWhiteSpace(launchToken))
        {
            _launchToken = null;
            return;
        }

        _launchToken = launchToken;
    }

    public void ConfigureEndpoint(Uri endpoint)
    {
        ArgumentNullException.ThrowIfNull(endpoint);
        if (!endpoint.IsAbsoluteUri ||
            endpoint.Scheme != Uri.UriSchemeHttp ||
            !IPAddress.TryParse(endpoint.Host, out var address) ||
            !IPAddress.IsLoopback(address))
            throw new ArgumentException(
                "The desktop web bridge must use an absolute HTTP loopback endpoint.",
                nameof(endpoint));

        Endpoint = new UriBuilder(endpoint)
        {
            Path = "/",
            Query = "",
            Fragment = ""
        }.Uri;
    }

    public void Start()
    {
        if (_listener is not null || string.IsNullOrWhiteSpace(_launchToken))
            return;

        var listener = new HttpListener();
        listener.Prefixes.Add(
            $"http://{Endpoint.Host}:{Endpoint.Port}/");

        try
        {
            listener.Start();
        }
        catch
        {
            listener.Close();
            return;
        }

        _listener = listener;
        _shutdown = new CancellationTokenSource();
        _ = ListenAsync(listener, _shutdown.Token);
    }

    public void SetState(string state, bool hubVisible)
    {
        lock (_gate)
        {
            _state = state;
            _hubVisible = hubVisible;
            _generation++;
        }
    }

    public void SetMonikerSplit(bool enabled)
    {
        lock (_gate)
        {
            _splitMoniker = enabled;
            _generation++;
        }
    }

    public void FlipMoniker()
    {
        lock (_gate)
        {
            _browserHalf = _browserHalf.Equals("left", StringComparison.OrdinalIgnoreCase)
                ? "right"
                : "left";
            _generation++;
        }
    }

    private async Task ListenAsync(
        HttpListener listener,
        CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            HttpListenerContext context;

            try
            {
                context = await listener.GetContextAsync();
            }
            catch when (cancellationToken.IsCancellationRequested)
            {
                return;
            }
            catch
            {
                continue;
            }

            _ = HandleAsync(context, cancellationToken);
        }
    }

    private async Task HandleAsync(
        HttpListenerContext context,
        CancellationToken cancellationToken)
    {
        try
        {
            var launchToken = context.Request.Headers["X-AnyApp-Launch-Token"]
                ?? context.Request.QueryString["token"];
            if (!TryGetAllowedOrigin(
                    context.Request.Headers["Origin"],
                    Environment.GetEnvironmentVariable("ANYAPP_ALLOWED_ORIGINS"),
                    out var allowedOrigin) ||
                (!context.Request.HttpMethod.Equals("OPTIONS", StringComparison.OrdinalIgnoreCase) &&
                 !IsValidToken(launchToken)))
            {
                context.Response.StatusCode = (int)HttpStatusCode.Forbidden;
                context.Response.Close();
                return;
            }

            if (context.Request.IsWebSocketRequest)
            {
                await HandleWebSocketAsync(context, cancellationToken);
                return;
            }

            if (context.Request.HttpMethod.Equals("OPTIONS", StringComparison.OrdinalIgnoreCase))
            {
                WriteHeaders(context.Response, allowedOrigin);
                context.Response.StatusCode = (int)HttpStatusCode.NoContent;
                context.Response.Close();
                return;
            }

            if (context.Request.HttpMethod.Equals("GET", StringComparison.OrdinalIgnoreCase) &&
                context.Request.Url?.AbsolutePath.Equals("/state", StringComparison.OrdinalIgnoreCase) == true)
            {
                await WriteJsonAsync(context, HttpStatusCode.OK, Snapshot(), allowedOrigin, cancellationToken);
                return;
            }

            if (context.Request.HttpMethod.Equals("POST", StringComparison.OrdinalIgnoreCase) &&
                context.Request.Url?.AbsolutePath.Equals("/creative/generate", StringComparison.OrdinalIgnoreCase) == true)
            {
                var creativeHost = _creativeModelHost;
                if (creativeHost is null)
                {
                    await WriteJsonAsync(context, HttpStatusCode.ServiceUnavailable,
                        new { error = "Creative generation is not configured by the AnyApp host." },
                        allowedOrigin, cancellationToken);
                    return;
                }

                if (!_creativeRequestSlots.Wait(0))
                {
                    await WriteJsonAsync(context, HttpStatusCode.TooManyRequests,
                        new { error = "The local creative host is at its concurrency limit." },
                        allowedOrigin, cancellationToken);
                    return;
                }

                try
                {
                    byte[] body;
                    try
                    {
                        body = await ReadBoundedCommandBodyAsync(context.Request.InputStream, cancellationToken);
                    }
                    catch (InvalidDataException)
                    {
                        await WriteJsonAsync(context, HttpStatusCode.RequestEntityTooLarge,
                            new { error = "The creative request exceeds the host body limit." },
                            allowedOrigin, cancellationToken);
                        return;
                    }

                    if (!TryParseCreativeModelRequest(body, out var creativeRequest) || creativeRequest is null)
                    {
                        await WriteJsonAsync(context, HttpStatusCode.BadRequest,
                            new { error = "The creative request is malformed or contains unsupported fields." },
                            allowedOrigin, cancellationToken);
                        return;
                    }

                    try
                    {
                        var creativeResponse = await creativeHost.GenerateAsync(creativeRequest, cancellationToken);
                        await WriteJsonAsync(context, HttpStatusCode.OK, creativeResponse, allowedOrigin, cancellationToken);
                    }
                    catch (ArgumentException)
                    {
                        await WriteJsonAsync(context, HttpStatusCode.BadRequest,
                            new { error = "The creative request failed host validation." },
                            allowedOrigin, cancellationToken);
                    }
                    catch (TimeoutException)
                    {
                        await WriteJsonAsync(context, HttpStatusCode.GatewayTimeout,
                            new { error = "The configured creative-model invocation timed out." },
                            allowedOrigin, cancellationToken);
                    }
                    catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
                    {
                        await WriteJsonAsync(context, HttpStatusCode.RequestTimeout,
                            new { error = "The creative-model invocation was cancelled." },
                            allowedOrigin, cancellationToken);
                    }
                    catch
                    {
                        await WriteJsonAsync(context, HttpStatusCode.BadGateway,
                            new { error = "The configured creative-model adapter failed." },
                            allowedOrigin, cancellationToken);
                    }
                }
                finally
                {
                    _creativeRequestSlots.Release();
                }

                return;
            }

            if (context.Request.HttpMethod.Equals("POST", StringComparison.OrdinalIgnoreCase) &&
                context.Request.Url?.AbsolutePath.Equals("/command", StringComparison.OrdinalIgnoreCase) == true)
            {
                byte[] body;
                try
                {
                    body = await ReadBoundedCommandBodyAsync(
                        context.Request.InputStream,
                        cancellationToken);
                }
                catch (InvalidDataException)
                {
                    context.Response.StatusCode = (int)HttpStatusCode.RequestEntityTooLarge;
                    context.Response.Close();
                    return;
                }

                if (!TryParseCommand(body, out var requestedCommand) ||
                    !TryExecuteCommand(requestedCommand))
                {
                    await WriteJsonAsync(
                        context,
                        HttpStatusCode.BadRequest,
                        new { accepted = false, error = "Invalid or unknown command." },
                        allowedOrigin,
                        cancellationToken);
                    return;
                }

                await WriteJsonAsync(
                    context,
                    HttpStatusCode.OK,
                    new { accepted = true, command = requestedCommand },
                    allowedOrigin,
                    cancellationToken);
                return;
            }

            await WriteJsonAsync(
                context,
                HttpStatusCode.NotFound,
                new { error = "Not found." },
                allowedOrigin,
                cancellationToken);
        }
        catch
        {
            try
            {
                context.Response.StatusCode = (int)HttpStatusCode.InternalServerError;
                context.Response.Close();
            }
            catch
            {
                // The bridge is optional presentation infrastructure.
            }
        }
    }

    private async Task HandleWebSocketAsync(
        HttpListenerContext context,
        CancellationToken cancellationToken)
    {
        HttpListenerWebSocketContext socketContext;

        try
        {
            socketContext = await context.AcceptWebSocketAsync(
                subProtocol: null,
                receiveBufferSize: 16 * 1024,
                keepAliveInterval: TimeSpan.FromSeconds(30));
        }
        catch
        {
            context.Response.StatusCode = (int)HttpStatusCode.BadRequest;
            context.Response.Close();
            return;
        }

        var id = Guid.NewGuid();
        var socket = socketContext.WebSocket;
        _clients[id] = socket;

        try
        {
            await SendAsync(
                socket,
                CreateEnvelope(
                    "welcome",
                    new
                    {
                        sessionId = id,
                        host = "AnyApp"
                    }),
                cancellationToken);

            await ReceiveLoopAsync(id, socket, cancellationToken);
        }
        finally
        {
            _clients.TryRemove(id, out _);

            try
            {
                if (socket.State is WebSocketState.Open or WebSocketState.CloseReceived)
                    await socket.CloseAsync(
                        WebSocketCloseStatus.NormalClosure,
                        "Session ended",
                        CancellationToken.None);
            }
            catch
            {
            }

            socket.Dispose();
        }
    }

    private async Task ReceiveLoopAsync(
        Guid sessionId,
        WebSocket socket,
        CancellationToken cancellationToken)
    {
        var buffer = new byte[64 * 1024];

        while (socket.State == WebSocketState.Open &&
               !cancellationToken.IsCancellationRequested)
        {
            using var message = new MemoryStream();
            WebSocketReceiveResult result;

            do
            {
                result = await socket.ReceiveAsync(
                    new ArraySegment<byte>(buffer),
                    cancellationToken);

                if (result.MessageType == WebSocketMessageType.Close)
                    return;

                if (result.MessageType != WebSocketMessageType.Text)
                    throw new InvalidOperationException(
                        "The AnyApp bridge accepts JSON text messages only.");

                if (message.Length + result.Count > buffer.Length)
                    throw new InvalidOperationException(
                        "The AnyApp bridge message exceeds the 64 KiB limit.");

                message.Write(buffer, 0, result.Count);
            }
            while (!result.EndOfMessage);

            if (!TryParseWebSocketEnvelope(
                    message.GetBuffer().AsSpan(0, checked((int)message.Length)),
                    out var type,
                    out var command,
                    out var errorCode,
                    out var errorMessage))
            {
                await SendAsync(
                    socket,
                    CreateEnvelope(
                        "error",
                        new { code = errorCode, message = errorMessage }),
                    cancellationToken);
                continue;
            }

            if (string.Equals(type, "hello", StringComparison.Ordinal))
            {
                await SendAsync(
                    socket,
                    CreateEnvelope(
                        "hello.ack",
                        new { sessionId, protocol = ProtocolVersion }),
                    cancellationToken);
            }
            else if (string.Equals(type, "heartbeat", StringComparison.Ordinal))
            {
                await SendAsync(
                    socket,
                    CreateEnvelope(
                        "heartbeat.ack",
                        new { sessionId, utc = DateTimeOffset.UtcNow }),
                    cancellationToken);
            }
            else if (string.Equals(type, "command", StringComparison.Ordinal))
            {
                if (!TryExecuteCommand(command))
                {
                    await SendAsync(
                        socket,
                        CreateEnvelope(
                            "error",
                            new { code = "unknown-command", message = "The requested command is not supported." }),
                        cancellationToken);
                    continue;
                }

                await SendAsync(
                    socket,
                    CreateEnvelope(
                        "command.ack",
                        new { sessionId }),
                    cancellationToken);
            }
            else if (string.Equals(type, "event", StringComparison.Ordinal))
            {
                await SendAsync(
                    socket,
                    CreateEnvelope(
                        "event.ack",
                        new { sessionId }),
                    cancellationToken);
            }
        }
    }

    internal static bool TryParseWebSocketEnvelope(
        ReadOnlySpan<byte> message,
        out string? type,
        out string? command,
        out string? errorCode,
        out string? errorMessage)
    {
        type = null;
        command = null;
        errorCode = null;
        errorMessage = null;

        try
        {
            using var document = JsonDocument.Parse(message.ToArray());
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                errorCode = "invalid-envelope";
                errorMessage = "The bridge message must be a JSON object.";
                return false;
            }

            if (!root.TryGetProperty("protocol", out var protocol) ||
                protocol.ValueKind != JsonValueKind.Number ||
                !protocol.TryGetInt32(out var version) ||
                version != ProtocolVersion)
            {
                errorCode = "protocol-version";
                errorMessage = $"Unsupported bridge protocol. Expected {ProtocolVersion}.";
                return false;
            }

            if (!root.TryGetProperty("type", out var typeElement) ||
                typeElement.ValueKind != JsonValueKind.String ||
                string.IsNullOrWhiteSpace(type = typeElement.GetString()))
            {
                errorCode = "invalid-envelope";
                errorMessage = "The bridge message requires a non-empty type.";
                return false;
            }

            if (type is not ("hello" or "heartbeat" or "command" or "event"))
            {
                type = null;
                errorCode = "unsupported-message-type";
                errorMessage = "The bridge message type is not supported.";
                return false;
            }

            if (type == "command")
            {
                if (!root.TryGetProperty("payload", out var payload) ||
                    payload.ValueKind != JsonValueKind.Object ||
                    !payload.TryGetProperty("command", out var commandElement) ||
                    commandElement.ValueKind != JsonValueKind.String ||
                    string.IsNullOrWhiteSpace(command = commandElement.GetString()))
                {
                    type = null;
                    command = null;
                    errorCode = "invalid-command";
                    errorMessage = "A command message requires a non-empty payload.command value.";
                    return false;
                }
            }

            return true;
        }
        catch (JsonException)
        {
            errorCode = "malformed-json";
            errorMessage = "The bridge message is not valid JSON.";
            return false;
        }
    }

    internal static async Task<byte[]> ReadBoundedCommandBodyAsync(
        Stream input,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);

        using var body = new MemoryStream();
        var buffer = new byte[8192];

        while (true)
        {
            var read = await input.ReadAsync(buffer, cancellationToken);
            if (read == 0)
                return body.ToArray();

            if (body.Length + read > MaxCommandBodyBytes)
                throw new InvalidDataException(
                    $"The AnyApp bridge command body exceeds the {MaxCommandBodyBytes}-byte limit.");

            body.Write(buffer, 0, read);
        }
    }

    internal static bool TryParseCreativeModelRequest(
        ReadOnlySpan<byte> body,
        out AnyAppCreativeModelRequest? request)
    {
        request = null;
        try
        {
            request = JsonSerializer.Deserialize<AnyAppCreativeModelRequest>(
                body,
                CreativeRequestJsonOptions);
            return request is not null;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    internal static bool TryParseCommand(
        ReadOnlySpan<byte> body,
        out string? command)
    {
        command = null;

        try
        {
            var parsedCommand = JsonSerializer.Deserialize<BridgeCommand>(
                body,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true })?.Command;
            if (string.IsNullOrWhiteSpace(parsedCommand))
                return false;

            command = parsedCommand;
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private bool TryExecuteCommand(string? command)
    {
        switch (command?.ToLowerInvariant())
        {
            case "return-hub":
                SetState("living", false);
                CommandReceived?.Invoke("return-hub");
                return true;

            case "split-moniker":
                SetMonikerSplit(true);
                CommandReceived?.Invoke("split-moniker");
                return true;

            case "whole-moniker":
                SetMonikerSplit(false);
                CommandReceived?.Invoke("whole-moniker");
                return true;

            case "flip-moniker":
                FlipMoniker();
                CommandReceived?.Invoke("flip-moniker");
                return true;

            default:
                return false;
        }
    }

    private async Task WriteJsonAsync(
        HttpListenerContext context,
        HttpStatusCode status,
        object payload,
        string allowedOrigin,
        CancellationToken cancellationToken)
    {
        var bytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(payload, ResponseJsonOptions));

        WriteHeaders(context.Response, allowedOrigin);
        context.Response.StatusCode = (int)status;
        context.Response.ContentType = "application/json; charset=utf-8";
        context.Response.ContentLength64 = bytes.Length;
        await context.Response.OutputStream.WriteAsync(bytes, cancellationToken);
        context.Response.Close();
    }

    private static void WriteHeaders(HttpListenerResponse response, string allowedOrigin)
    {
        foreach (var header in CreateCorsHeaders(allowedOrigin))
            response.Headers[header.Key] = header.Value;
    }

    internal static IReadOnlyDictionary<string, string> CreateCorsHeaders(string allowedOrigin) =>
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["Access-Control-Allow-Origin"] = allowedOrigin,
            ["Vary"] = "Origin",
            ["Access-Control-Allow-Methods"] = "GET,POST,OPTIONS",
            ["Access-Control-Allow-Headers"] = "Content-Type, X-AnyApp-Launch-Token"
        };

    private static async Task SendAsync(
        WebSocket socket,
        string message,
        CancellationToken cancellationToken)
    {
        var bytes = Encoding.UTF8.GetBytes(message);

        await socket.SendAsync(
            new ArraySegment<byte>(bytes),
            WebSocketMessageType.Text,
            endOfMessage: true,
            cancellationToken);
    }

    private static string CreateEnvelope(string type, object payload) =>
        JsonSerializer.Serialize(
            new
            {
                protocol = ProtocolVersion,
                type,
                sequence = 0,
                timestampUtc = DateTimeOffset.UtcNow,
                payload
            });

    private bool IsValidToken(string? token)
    {
        var expected = _launchToken;
        return expected is not null &&
               token is not null &&
               FixedEquals(token, expected);
    }

    private static bool FixedEquals(string left, string right)
    {
        var leftBytes = Encoding.UTF8.GetBytes(left);
        var rightBytes = Encoding.UTF8.GetBytes(right);

        return CryptographicOperations.FixedTimeEquals(leftBytes, rightBytes);
    }

    private static bool IsAllowedOrigin(string? origin) =>
        IsAllowedOrigin(origin, Environment.GetEnvironmentVariable("ANYAPP_ALLOWED_ORIGINS"));

    internal static bool IsAllowedOrigin(string? origin, string? configuredOrigins) =>
        TryGetAllowedOrigin(origin, configuredOrigins, out _);

    internal static bool TryGetAllowedOrigin(
        string? origin,
        string? configuredOrigins,
        out string allowedOrigin)
    {
        allowedOrigin = string.Empty;
        if (!TryNormalizeOrigin(origin, out var requestedOrigin))
            return false;

        var configured = string.IsNullOrWhiteSpace(configuredOrigins)
            ? "https://lemon-ground-09f542010.1.azurestaticapps.net"
            : configuredOrigins;

        var match = configured
            .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(value => TryNormalizeOrigin(value, out var normalized) ? normalized : null)
            .FirstOrDefault(value => value is not null &&
                string.Equals(requestedOrigin, value, StringComparison.OrdinalIgnoreCase));

        if (match is null)
            return false;

        allowedOrigin = match;
        return true;
    }

    private static bool TryNormalizeOrigin(string? value, out string normalizedOrigin)
    {
        normalizedOrigin = string.Empty;

        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) ||
            !string.IsNullOrEmpty(uri.UserInfo) ||
            uri.AbsolutePath != "/" ||
            value!.Contains('?') ||
            value.Contains('#'))
        {
            return false;
        }

        normalizedOrigin = uri.GetLeftPart(UriPartial.Authority);
        return true;
    }

    private object Snapshot()
    {
        lock (_gate)
        {
            return new
            {
                protocol = ProtocolVersion,
                state = _state,
                hubVisible = _hubVisible,
                splitMoniker = _splitMoniker,
                browserHalf = _browserHalf,
                generation = _generation,
                endpoint = Endpoint.AbsoluteUri
            };
        }
    }

    public void Dispose()
    {
        _shutdown?.Cancel();

        try { _listener?.Stop(); }
        catch { }

        foreach (var client in _clients.Values)
        {
            try { client.Dispose(); }
            catch { }
        }

        _clients.Clear();
        _shutdown?.Dispose();
        _shutdown = null;
        _creativeModelHost?.Dispose();
        _creativeModelHost = null;
        _listener = null;
    }

    private sealed record BridgeCommand(string? Command);
}