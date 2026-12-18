#if WORKSHOP_USE_REPOSITORY_SOURCES
using TheSingularityWorkshop.FSM_COS;

namespace TheSingularityWorkshop.AnyApp;

/// <summary>
/// Runtime-scoped configuration source for immutable portable Experience snapshots.
/// Portable ontology identities are projected only through the binding set returned by
/// the same Repository closure preload used for composition.
/// </summary>
internal sealed class PortableExperienceConfigurationSource : IMicroBundleConfigurationSource
{
    private readonly ulong _runtimeId;
    private readonly IReadOnlyDictionary<(ulong BundleId, string Version), byte[]> _snapshots;
    private readonly IMicroBundleConfigurationSource? _hostLocalFallback;

    public PortableExperienceConfigurationSource(
        ulong runtimeId,
        IEnumerable<PortableExperienceConfigurationSnapshot> snapshots,
        PlatformMicroBundleDomainBindingSet bindings,
        IMicroBundleConfigurationSource? hostLocalFallback = null)
    {
        if (runtimeId == 0)
            throw new ArgumentOutOfRangeException(nameof(runtimeId));
        ArgumentNullException.ThrowIfNull(snapshots);
        ArgumentNullException.ThrowIfNull(bindings);

        _runtimeId = runtimeId;
        _hostLocalFallback = hostLocalFallback;
        var resolved = new Dictionary<(ulong BundleId, string Version), byte[]>();

        foreach (var snapshot in snapshots)
        {
            ArgumentNullException.ThrowIfNull(snapshot);
            var bytes = snapshot.Validate();

            if (!bindings.TryGetByOntology(snapshot.Ontology, out var binding) || binding is null)
                throw new InvalidOperationException(
                    $"Portable configuration '{snapshot.Ontology}' is not part of the materialized MicroBundle closure.");

            if (!string.Equals(binding.Version, snapshot.BundleVersion, StringComparison.Ordinal))
                throw new InvalidOperationException(
                    $"Portable configuration '{snapshot.Ontology}' requests version '{snapshot.BundleVersion}', " +
                    $"but the materialized binding is version '{binding.Version}'.");

            if (binding.DomainBundleId == 0 ||
                !string.Equals(binding.CanonicalOntology, snapshot.Ontology, StringComparison.Ordinal) ||
                !string.Equals(binding.Bundle.Descriptor.Version, snapshot.BundleVersion, StringComparison.Ordinal))
                throw new InvalidOperationException(
                    $"Portable configuration '{snapshot.Ontology}' does not match its explicit Domain binding.");

            if (!resolved.TryAdd((binding.DomainBundleId, binding.Version), bytes.ToArray()))
                throw new InvalidOperationException(
                    $"Portable configuration for Domain MicroBundle {binding.DomainBundleId} version '{binding.Version}' is duplicated.");
        }

        _snapshots = new System.Collections.ObjectModel.ReadOnlyDictionary<(ulong BundleId, string Version), byte[]>(resolved);
    }

    public bool TryGetConfiguration(
        ulong runtimeId,
        ulong bundleId,
        string version,
        out ReadOnlyMemory<byte> configuration)
    {
        configuration = default;
        if (runtimeId != _runtimeId)
            return false;

        if (_snapshots.TryGetValue((bundleId, version), out var bytes))
        {
            configuration = new ReadOnlyMemory<byte>(bytes);
            return true;
        }

        return _hostLocalFallback is not null &&
               _hostLocalFallback.TryGetConfiguration(runtimeId, bundleId, version, out configuration);
    }
}
#endif
