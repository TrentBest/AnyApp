#if WORKSHOP_USE_REPOSITORY_SOURCES
using System.IO;
using System.Text;
using TheSingularityWorkshop.MicroBundleDomain;
using CanonicalExperienceManifest = TheSingularityWorkshop.Experiences.Contracts.ExperienceManifest;

namespace TheSingularityWorkshop.AnyApp;

/// <summary>
/// Adapts the Experiences-owned schema-v1 publication document to AnyApp's portable
/// MicroBundle root contract without assigning host-local runtime IDs or numeric bundle IDs.
/// </summary>
public sealed record CanonicalExperiencePublicationAdapter(CanonicalExperienceManifest Manifest)
{
    /// <summary>Parses and validates the canonical Experiences publication document.</summary>
    public static CanonicalExperiencePublicationAdapter Parse(ReadOnlyMemory<byte> content)
    {
        if (content.IsEmpty)
            throw new InvalidDataException("The canonical Experience publication document is empty.");

        string json;
        try
        {
            json = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true)
                .GetString(content.Span);
        }
        catch (DecoderFallbackException exception)
        {
            throw new InvalidDataException("The canonical Experience publication document is not valid UTF-8.", exception);
        }

        return new CanonicalExperiencePublicationAdapter(CanonicalExperienceManifest.Parse(json));
    }

    /// <summary>
    /// Returns the exact immutable artifact roots in the canonical document as portable
    /// MicroBundle references. Ontology strings remain strings; no repository or FSM_COS
    /// numeric handle is synthesized. Hashes are normalized to the portable contract's
    /// lowercase representation without changing their byte identity.
    /// </summary>
    public IReadOnlyList<PortableMicroBundleReference> ToPortableArtifactRoots()
    {
        Manifest.Validate();
        if (Manifest.Requirements.Any(requirement => requirement.Required))
            throw new InvalidOperationException(
                "The canonical Experience declares required semantic capabilities. Resolve them through Experiences.Contracts.ExperienceManifestResolver using verified provider metadata before projecting artifact roots.");

        return Array.AsReadOnly(Manifest.Artifacts
            .OrderBy(artifact => artifact.StableKey, StringComparer.Ordinal)
            .Select(artifact => new PortableMicroBundleReference(
                artifact.BundleId,
                artifact.Version,
                artifact.Sha256.ToLowerInvariant()))
            .ToArray());
    }
}
#endif
