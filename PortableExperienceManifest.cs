#if WORKSHOP_USE_REPOSITORY_SOURCES
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using TheSingularityWorkshop.MicroBundleDomain;

namespace TheSingularityWorkshop.AnyApp;

/// <summary>
/// Portable, host-owned Experience publication document. It contains semantic MicroBundle
/// identities only; Repository storage addresses and FSM_COS platform slots are never serialized.
/// </summary>
public sealed record PortableExperienceManifest(
    int SchemaVersion,
    ulong ExperienceId,
    string Version,
    ulong RuntimeId,
    IReadOnlyList<PortableExperienceRoot> Roots,
    IReadOnlyList<PortableExperienceConfigurationSnapshot>? Configurations = null)
{
    public const int CurrentSchemaVersion = 1;

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
    };

    /// <summary>Creates a validated schema-v1 document from portable MicroBundle references.</summary>
    public static PortableExperienceManifest Create(
        ulong experienceId,
        string version,
        ulong runtimeId,
        IEnumerable<PortableMicroBundleReference> roots,
        IEnumerable<PortableExperienceConfigurationSnapshot>? configurations = null)
    {
        ArgumentNullException.ThrowIfNull(roots);
        var document = new PortableExperienceManifest(
            CurrentSchemaVersion,
            experienceId,
            version,
            runtimeId,
            roots.Select(root => new PortableExperienceRoot(
                root.Ontology,
                root.Version,
                root.Sha256 ?? string.Empty)).ToArray(),
            configurations?.Select(configuration => configuration with { }).ToArray());
        document.Validate();
        return document;
    }

    /// <summary>Validates the complete portable document before it crosses a storage or activation boundary.</summary>
    public void Validate()
    {
        if (SchemaVersion != CurrentSchemaVersion)
            throw new InvalidDataException($"Unsupported portable Experience schema version {SchemaVersion}.");

        if (ExperienceId == 0)
            throw new InvalidDataException("A portable Experience must have a non-zero Experience identifier.");

        if (string.IsNullOrWhiteSpace(Version) ||
            !string.Equals(Version, Version.Trim(), StringComparison.Ordinal) ||
            Version.Contains('/') || Version.Contains('\\') ||
            Version.Any(char.IsControl))
            throw new InvalidDataException("A portable Experience must have a safe, exact version.");

        if (RuntimeId == 0)
            throw new InvalidDataException("A portable Experience must have a non-zero runtime identifier.");

        if (Roots is null || Roots.Count == 0)
            throw new InvalidDataException("A portable Experience must declare at least one composition root.");

        var ontologies = new HashSet<string>(StringComparer.Ordinal);
        foreach (var root in Roots)
        {
            if (root is null)
                throw new InvalidDataException("A portable Experience cannot contain a null composition root.");

            if (root.Sha256 is null ||
                root.Sha256.Length != 64 ||
                root.Sha256.Any(character =>
                    !((character >= '0' && character <= '9') || (character >= 'a' && character <= 'f'))))
                throw new InvalidDataException(
                    "Every portable Experience root must use a lowercase, exact SHA-256 content pin.");

            PortableMicroBundleReference reference;
            try
            {
                reference = new PortableMicroBundleReference(root.Ontology, root.Version, root.Sha256);
            }
            catch (ArgumentException exception)
            {
                throw new InvalidDataException("A portable Experience contains an invalid MicroBundle identity.", exception);
            }

            if (!reference.IsContentPinned ||
                !string.Equals(reference.Sha256, root.Sha256, StringComparison.Ordinal))
                throw new InvalidDataException("Every portable Experience root must use a lowercase, exact SHA-256 content pin.");

            if (!ontologies.Add(reference.Ontology))
                throw new InvalidDataException($"Portable Experience root ontology '{reference.Ontology}' is duplicated.");
        }

        var configuredOntologies = new HashSet<string>(StringComparer.Ordinal);
        foreach (var configuration in Configurations ?? Array.Empty<PortableExperienceConfigurationSnapshot>())
        {
            if (configuration is null)
                throw new InvalidDataException("A portable Experience cannot contain a null configuration snapshot.");
            configuration.Validate();
            if (!configuredOntologies.Add(configuration.Ontology))
                throw new InvalidDataException($"Portable Experience configuration for ontology '{configuration.Ontology}' is duplicated.");
        }
    }

    /// <summary>Returns the portable references after validating the complete document.</summary>
    public IReadOnlyList<PortableMicroBundleReference> ToPortableReferences()
    {
        Validate();
        return Array.AsReadOnly(Roots.Select(root =>
            new PortableMicroBundleReference(root.Ontology, root.Version, root.Sha256)).ToArray());
    }

    /// <summary>Serializes a validated document as deterministic compact UTF-8 JSON.</summary>
    public byte[] Serialize()
    {
        Validate();
        return JsonSerializer.SerializeToUtf8Bytes(this, JsonOptions);
    }

    /// <summary>Parses and validates a serialized portable Experience document.</summary>
    public static PortableExperienceManifest Parse(ReadOnlyMemory<byte> content)
    {
        if (content.IsEmpty)
            throw new InvalidDataException("The portable Experience document is empty.");

        PortableExperienceManifest document;
        try
        {
            document = JsonSerializer.Deserialize<PortableExperienceManifest>(content.Span, JsonOptions)
                ?? throw new InvalidDataException("The portable Experience document did not contain an object.");
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException("The portable Experience document is not valid schema JSON.", exception);
        }

        document.Validate();
        return document;
    }
}

/// <summary>One semantic, content-pinned portable MicroBundle composition root.</summary>
public sealed record PortableExperienceRoot(string Ontology, string Version, string Sha256);
#endif


/// <summary>Deterministic, content-pinned resolved configuration bytes for one portable MicroBundle.</summary>
public sealed record PortableExperienceConfigurationSnapshot(
    string Ontology,
    string BundleVersion,
    string ConfigurationBase64,
    string Sha256)
{
    public const int MaximumConfigurationBytes = 64 * 1024 * 1024;

    /// <summary>Copies resolved configuration bytes into a portable snapshot.</summary>
    public static PortableExperienceConfigurationSnapshot Create(
        string ontology, string bundleVersion, ReadOnlyMemory<byte> configuration)
    {
        if (configuration.Length > MaximumConfigurationBytes)
            throw new InvalidDataException($"Portable configuration exceeds {MaximumConfigurationBytes} bytes.");
        var copied = configuration.ToArray();
        return new PortableExperienceConfigurationSnapshot(
            ontology,
            bundleVersion,
            Convert.ToBase64String(copied),
            Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(copied)).ToLowerInvariant());
    }

    /// <summary>Validates identity, canonical Base64 encoding, size, and exact lowercase SHA-256.</summary>
    public byte[] Validate()
    {
        try
        {
            _ = new PortableMicroBundleReference(Ontology, BundleVersion, new string('0', 64));
        }
        catch (ArgumentException exception)
        {
            throw new InvalidDataException("Portable configuration contains an invalid MicroBundle identity.", exception);
        }

        if (ConfigurationBase64 is null)
            throw new InvalidDataException("Portable configuration must contain a Base64 payload.");

        byte[] bytes;
        try { bytes = Convert.FromBase64String(ConfigurationBase64); }
        catch (FormatException exception)
        {
            throw new InvalidDataException("Portable configuration is not valid Base64.", exception);
        }

        if (bytes.Length > MaximumConfigurationBytes)
            throw new InvalidDataException($"Portable configuration exceeds {MaximumConfigurationBytes} bytes.");
        if (!string.Equals(Convert.ToBase64String(bytes), ConfigurationBase64, StringComparison.Ordinal))
            throw new InvalidDataException("Portable configuration must use canonical Base64 encoding.");

        var actual = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes)).ToLowerInvariant();
        if (Sha256 is null || Sha256.Length != 64 || Sha256.Any(c => !((c >= '0' && c <= '9') || (c >= 'a' && c <= 'f'))) ||
            !string.Equals(actual, Sha256, StringComparison.Ordinal))
            throw new InvalidDataException("Portable configuration must use an exact lowercase SHA-256 content pin.");
        return bytes;
    }
}
