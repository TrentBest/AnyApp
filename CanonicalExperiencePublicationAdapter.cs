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

    /// <summary>
    /// Resolves semantic requirements and the complete immutable dependency closure through the
    /// Experiences-owned resolver, then creates an AnyApp portable launch document. Selected
    /// provider artifacts are explicit portable roots; Repository still owns byte retrieval and
    /// dependency verification, and FSM_COS still owns local slot binding and composition.
    /// </summary>
    public CanonicalExperiencePortableProjection ResolvePortableProjection(
        ulong runtimeId,
        IEnumerable<TheSingularityWorkshop.Experiences.Contracts.SemanticCapabilityProvider> providers,
        IEnumerable<TheSingularityWorkshop.Experiences.Contracts.ArtifactDescriptor> catalog)
    {
        Manifest.Validate();
        ArgumentNullException.ThrowIfNull(providers);
        ArgumentNullException.ThrowIfNull(catalog);

        var resolution = TheSingularityWorkshop.Experiences.Contracts.ExperienceManifestResolver.Resolve(
            Manifest, providers, catalog);
        if (!resolution.Success)
        {
            var details = string.Join(" ", resolution.Issues.Select(issue => $"{issue.Code}: {issue.Message}"));
            throw new InvalidOperationException(
                $"The canonical Experience cannot be projected to AnyApp until its semantic requirements and artifact closure resolve: {details}");
        }

        var resolvedKeys = resolution.OrderedArtifacts
            .Select(artifact => artifact.Identity.StableKey)
            .ToHashSet(StringComparer.Ordinal);
        var portableRoots = Manifest.Artifacts
            .Concat(resolution.CapabilitySelections.Select(selection => selection.Provider.Artifact))
            .GroupBy(artifact => artifact.StableKey, StringComparer.Ordinal)
            .Select(group => group.First())
            .OrderBy(artifact => artifact.StableKey, StringComparer.Ordinal)
            .ToArray();

        if (portableRoots.Any(root => !resolvedKeys.Contains(root.StableKey)))
            throw new InvalidOperationException(
                "The Experiences resolver returned a closure that does not contain every declared root and selected capability provider.");

        var portableManifest = PortableExperienceManifest.Create(
            Manifest.ExperienceId,
            Manifest.Version,
            runtimeId,
            portableRoots.Select(root => new PortableMicroBundleReference(
                root.BundleId,
                root.Version,
                root.Sha256.ToLowerInvariant())));

        return new CanonicalExperiencePortableProjection(
            portableManifest,
            Array.AsReadOnly(resolution.CapabilitySelections.ToArray()),
            Array.AsReadOnly(resolution.OrderedArtifacts.Select(artifact => artifact.Identity).ToArray()));
    }
}

/// <summary>
/// A resolved AnyApp launch projection retaining the canonical capability selections and
/// dependency-first immutable closure as evidence alongside the serialized portable document.
/// </summary>
public sealed record CanonicalExperiencePortableProjection(
    PortableExperienceManifest PortableManifest,
    IReadOnlyList<TheSingularityWorkshop.Experiences.Contracts.CapabilityProviderSelection> CapabilitySelections,
    IReadOnlyList<TheSingularityWorkshop.Experiences.Contracts.ArtifactIdentity> OrderedArtifacts);
#endif
