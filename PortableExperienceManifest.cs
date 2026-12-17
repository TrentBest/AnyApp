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
    IReadOnlyList<PortableExperienceRoot> Roots)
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
        IEnumerable<PortableMicroBundleReference> roots)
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
                root.Sha256 ?? string.Empty)).ToArray());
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
