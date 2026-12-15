using Xunit;

namespace TheSingularityWorkshop.AnyApp.Tests;

public sealed class AnyAppWebBridgeTests
{
    [Fact]
    public void HostEndpointConfigurationIsIndependentOfExperienceBundleOverrides()
    {
        using var bridge = new AnyAppWebBridge();

        bridge.ConfigureEndpoint(new Uri("http://127.0.0.1:48157/custom-path?ignored=true"));

        Assert.Equal("http://127.0.0.1:48157/", bridge.Endpoint.AbsoluteUri);
    }

    [Fact]
    public void HostEndpointConfigurationRejectsNonLoopbackEndpoints()
    {
        using var bridge = new AnyAppWebBridge();

        Assert.Throws<ArgumentException>(() =>
            bridge.ConfigureEndpoint(new Uri("https://example.com/")));
        Assert.Throws<ArgumentException>(() =>
            bridge.ConfigureEndpoint(new Uri("http://192.0.2.10:48156/")));
    }

    [Theory]
    [InlineData("http://localhost:5173")]
    [InlineData("http://127.0.0.1:48156")]
    [InlineData("http://[::1]:5173")]
    public void OriginPolicyRejectsLoopbackOriginsUnlessExplicitlyConfigured(string origin)
    {
        Assert.False(AnyAppWebBridge.IsAllowedOrigin(origin, null));
    }

    [Fact]
    public void OriginPolicyAllowsOnlyTheExactConfiguredOrigin()
    {
        const string allowedOrigin = "http://localhost:5173";

        Assert.True(AnyAppWebBridge.IsAllowedOrigin(allowedOrigin, allowedOrigin));
        Assert.False(AnyAppWebBridge.IsAllowedOrigin("http://localhost:5174", allowedOrigin));
        Assert.False(AnyAppWebBridge.IsAllowedOrigin("https://localhost:5173", allowedOrigin));
        Assert.False(AnyAppWebBridge.IsAllowedOrigin("http://127.0.0.1:5173", allowedOrigin));
    }

    [Theory]
    [InlineData("http://user@localhost:5173")]
    [InlineData("http://localhost:5173/untrusted-path")]
    [InlineData("http://localhost:5173/?token=secret")]
    [InlineData("http://localhost:5173/#fragment")]
    [InlineData("http://localhost:5173?")]
    [InlineData("http://localhost:5173/#")]
    [InlineData("null")]
    [InlineData("")]
    public void OriginPolicyRejectsMalformedOrNonOriginValues(string origin)
    {
        Assert.False(AnyAppWebBridge.IsAllowedOrigin(origin, "http://localhost:5173"));
    }

    [Theory]
    [InlineData("http://localhost:5173/path")]
    [InlineData("http://localhost:5173?query=value")]
    [InlineData("http://localhost:5173/#fragment")]
    [InlineData("*")]
    [InlineData("https://*.example.com")]
    [InlineData("ftp://localhost:5173")]
    public void OriginPolicyIgnoresInvalidAllowlistEntries(string configuredOrigin)
    {
        Assert.False(AnyAppWebBridge.IsAllowedOrigin(
            "http://localhost:5173",
            configuredOrigin));
    }

    [Fact]
    public void OriginPolicyAllowsOnlyTheConfiguredWorkshopDefault()
    {
        Assert.True(AnyAppWebBridge.IsAllowedOrigin(
            "https://lemon-ground-09f542010.1.azurestaticapps.net",
            null));
        Assert.False(AnyAppWebBridge.IsAllowedOrigin("http://localhost:5173", null));
    }

    [Fact]
    public async Task CommandBodyReaderAcceptsExactlyTheConfiguredLimit()
    {
        var bytes = new byte[AnyAppWebBridge.MaxCommandBodyBytes];

        var result = await AnyAppWebBridge.ReadBoundedCommandBodyAsync(
            new MemoryStream(bytes));

        Assert.Equal(bytes, result);
    }

    [Fact]
    public async Task CommandBodyReaderRejectsOversizedChunkedBodies()
    {
        var bytes = new byte[AnyAppWebBridge.MaxCommandBodyBytes + 1];

        await Assert.ThrowsAsync<InvalidDataException>(() =>
            AnyAppWebBridge.ReadBoundedCommandBodyAsync(new MemoryStream(bytes)));
    }

    [Fact]
    public void OriginPolicyReturnsOnlyTheNormalizedAllowedOriginForCors()
    {
        Assert.True(AnyAppWebBridge.TryGetAllowedOrigin(
            "http://localhost:5173",
            "http://localhost:5173;https://example.com",
            out var allowedOrigin));
        Assert.Equal("http://localhost:5173", allowedOrigin);

        Assert.False(AnyAppWebBridge.TryGetAllowedOrigin(
            "http://localhost:5174",
            "http://localhost:5173",
            out allowedOrigin));
        Assert.Equal(string.Empty, allowedOrigin);
    }

    [Fact]
    public void CorsHeadersEchoTheValidatedOriginAndDeclareVary()
    {
        var headers = AnyAppWebBridge.CreateCorsHeaders("http://localhost:5173");

        Assert.Equal("http://localhost:5173", headers["Access-Control-Allow-Origin"]);
        Assert.Equal("Origin", headers["Vary"]);
        Assert.Equal("GET,POST,OPTIONS", headers["Access-Control-Allow-Methods"]);
        Assert.Equal("Content-Type, X-AnyApp-Launch-Token", headers["Access-Control-Allow-Headers"]);
        Assert.DoesNotContain("*", headers["Access-Control-Allow-Origin"]);
    }

    [Theory]
    [InlineData("{")]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("{\"command\":\"   \"}")]
    public void CommandParserRejectsMalformedOrEmptyCommands(string json)
    {
        Assert.False(AnyAppWebBridge.TryParseCommand(
            System.Text.Encoding.UTF8.GetBytes(json),
            out var command));
        Assert.Null(command);
    }

    [Fact]
    public void CommandParserReturnsKnownCommandPayload()
    {
        Assert.True(AnyAppWebBridge.TryParseCommand(
            System.Text.Encoding.UTF8.GetBytes("{\"command\":\"return-hub\"}"),
            out var command));
        Assert.Equal("return-hub", command);
    }

    [Theory]
    [InlineData("{", "malformed-json")]
    [InlineData("null", "invalid-envelope")]
    [InlineData("[]", "invalid-envelope")]
    [InlineData("{\"type\":\"hello\"}", "protocol-version")]
    [InlineData("{\"protocol\":2,\"type\":\"hello\"}", "protocol-version")]
    [InlineData("{\"protocol\":\"1\",\"type\":\"hello\"}", "protocol-version")]
    [InlineData("{\"protocol\":1.5,\"type\":\"hello\"}", "protocol-version")]
    [InlineData("{\"protocol\":1}", "invalid-envelope")]
    [InlineData("{\"protocol\":1,\"type\":7}", "invalid-envelope")]
    [InlineData("{\"protocol\":1,\"type\":\"unknown\"}", "unsupported-message-type")]
    [InlineData("{\"protocol\":1,\"type\":\"command\"}", "invalid-command")]
    [InlineData("{\"protocol\":1,\"type\":\"command\",\"payload\":[]}", "invalid-command")]
    [InlineData("{\"protocol\":1,\"type\":\"command\",\"payload\":{\"command\":\" \"}}", "invalid-command")]
    [InlineData("{\"protocol\":1,\"type\":\"command\",\"payload\":{\"command\":7}}", "invalid-command")]
    [InlineData("{\"protocol\":1,\"type\":\"command\",\"payload\":{\"command\":null}}", "invalid-command")]
    public void WebSocketParserRejectsMalformedOrUnsupportedEnvelopes(
        string json,
        string expectedErrorCode)
    {
        Assert.False(AnyAppWebBridge.TryParseWebSocketEnvelope(
            System.Text.Encoding.UTF8.GetBytes(json),
            out var type,
            out var command,
            out var errorCode,
            out var errorMessage));

        Assert.Null(type);
        Assert.Null(command);
        Assert.Equal(expectedErrorCode, errorCode);
        Assert.False(string.IsNullOrWhiteSpace(errorMessage));
    }

    [Theory]
    [InlineData("{\"protocol\":1,\"type\":\"hello\"}", "hello", null)]
    [InlineData("{\"protocol\":1,\"type\":\"heartbeat\"}", "heartbeat", null)]
    [InlineData("{\"protocol\":1,\"type\":\"event\"}", "event", null)]
    [InlineData("{\"protocol\":1,\"type\":\"command\",\"payload\":{\"command\":\"return-hub\"}}", "command", "return-hub")]
    public void WebSocketParserAcceptsSupportedEnvelopes(
        string json,
        string expectedType,
        string? expectedCommand)
    {
        Assert.True(AnyAppWebBridge.TryParseWebSocketEnvelope(
            System.Text.Encoding.UTF8.GetBytes(json),
            out var type,
            out var command,
            out var errorCode,
            out var errorMessage));

        Assert.Equal(expectedType, type);
        Assert.Equal(expectedCommand, command);
        Assert.Null(errorCode);
        Assert.Null(errorMessage);
    }

    [Fact]
    public void CreativeModelParserAcceptsTheVersionedBoundedRequestShape()
    {
        const string json = """
            {
              "schema": "hermit.model-generation-request/1",
              "correlationId": "8a7f34a1-bf80-4f8c-96a1-01a0cc7b5e21",
              "purpose": "creation",
              "systemPrompt": "You are Hermit.",
              "prompt": "Create a field note."
            }
            """;

        Assert.True(AnyAppWebBridge.TryParseCreativeModelRequest(
            System.Text.Encoding.UTF8.GetBytes(json),
            out var request));
        Assert.NotNull(request);
        Assert.Equal(AnyAppCreativeModelHost.RequestSchema, request.Schema);
        Assert.Equal("creation", request.Purpose);
    }

    [Fact]
    public void CreativeModelParserRejectsCallerSuppliedProviderConfiguration()
    {
        const string json = """
            {
              "schema": "hermit.model-generation-request/1",
              "correlationId": "8a7f34a1-bf80-4f8c-96a1-01a0cc7b5e21",
              "purpose": "creation",
              "systemPrompt": "You are Hermit.",
              "prompt": "Create a field note.",
              "profileId": "caller-selected-profile"
            }
            """;

        Assert.False(AnyAppWebBridge.TryParseCreativeModelRequest(
            System.Text.Encoding.UTF8.GetBytes(json),
            out var request));
        Assert.Null(request);
    }

    [Fact]
    public void CreativeModelParserRejectsMalformedOrNullRequests()
    {
        Assert.False(AnyAppWebBridge.TryParseCreativeModelRequest(
            System.Text.Encoding.UTF8.GetBytes("{"),
            out var malformed));
        Assert.Null(malformed);

        Assert.False(AnyAppWebBridge.TryParseCreativeModelRequest(
            System.Text.Encoding.UTF8.GetBytes("null"),
            out var nullRequest));
        Assert.Null(nullRequest);
    }

}