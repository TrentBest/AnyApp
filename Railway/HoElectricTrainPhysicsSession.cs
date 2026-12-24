#if WORKSHOP_USE_REPOSITORY_SOURCES
using TheSingularityWorkshop.Physics.Mechanics;

namespace TheSingularityWorkshop.AnyApp.Railway;

/// <summary>
/// Track conditions at one integrated route-distance coordinate. Geometry may use
/// this same distance to present a pose, but it does not prescribe vehicle motion.
/// </summary>
public readonly record struct HoRailwayTrackSample(
    double GradeRadians,
    double SupplyVoltageVolts,
    double SupplyCurrentLimitAmperes)
{
    public void Validate()
    {
        if (!double.IsFinite(GradeRadians) || Math.Abs(GradeRadians) > Math.PI / 4d)
            throw new ArgumentOutOfRangeException(nameof(GradeRadians));
        if (!double.IsFinite(SupplyVoltageVolts) || SupplyVoltageVolts < 0d)
            throw new ArgumentOutOfRangeException(nameof(SupplyVoltageVolts));
        if (!double.IsFinite(SupplyCurrentLimitAmperes) || SupplyCurrentLimitAmperes < 0d)
            throw new ArgumentOutOfRangeException(nameof(SupplyCurrentLimitAmperes));
    }
}

/// <summary>
/// Supplies local rail grade and electrical conditions at a route-distance coordinate.
/// Implementations own track topology and condition lookup, not vehicle movement.
/// </summary>
public interface IHoRailwayTrackEnvironment
{
    HoRailwayTrackSample SampleAtRouteDistance(double distanceMetres);
}

/// <summary>
/// Native-host adapter that advances the Physics-owned HO locomotive/consist model.
/// Controller input is intent only; authoritative speed and distance come from Physics.
/// </summary>
public sealed class HoElectricTrainPhysicsSession
{
    private readonly HoElectricTrainStepper.LocomotiveDefinition _locomotive;
    private readonly HoElectricTrainStepper.Consist _consist;
    private readonly IHoRailwayTrackEnvironment _track;
    private readonly double _fixedStepSeconds;
    private HoElectricTrainStepper.ControllerCommand _command;

    public HoElectricTrainPhysicsSession(
        HoElectricTrainStepper.LocomotiveDefinition locomotive,
        HoElectricTrainStepper.Consist consist,
        IHoRailwayTrackEnvironment track,
        double fixedStepSeconds = 1d / 120d,
        HoElectricTrainStepper.TrainState? initialState = null)
    {
        ArgumentNullException.ThrowIfNull(locomotive);
        ArgumentNullException.ThrowIfNull(consist);
        ArgumentNullException.ThrowIfNull(track);
        locomotive.Validate();
        if (!double.IsFinite(fixedStepSeconds) || fixedStepSeconds <= 0d || fixedStepSeconds > 0.25d)
            throw new ArgumentOutOfRangeException(nameof(fixedStepSeconds));

        _locomotive = locomotive;
        _consist = consist;
        _track = track;
        _fixedStepSeconds = fixedStepSeconds;
        State = initialState ?? new HoElectricTrainStepper.TrainState(0, 0d, 0d, 0d, 0d, 0d);
        if (!State.IsValid)
            throw new ArgumentException("Initial train state must be valid.", nameof(initialState));
    }

    /// <summary>The last Physics-calculated authoritative train state.</summary>
    public HoElectricTrainStepper.TrainState State { get; private set; }

    /// <summary>The full force/power/slip evidence from the most recent step.</summary>
    public HoElectricTrainStepper.StepObservation? LastObservation { get; private set; }

    public double FixedStepSeconds => _fixedStepSeconds;

    /// <summary>Updates bounded player/controller intent; does not mutate physical state.</summary>
    public void SetControllerCommand(HoElectricTrainStepper.ControllerCommand command)
    {
        command.Validate();
        _command = command;
    }

    /// <summary>
    /// Samples track conditions at the current Physics-integrated distance, then
    /// advances exactly one fixed step. No spline or render transform is an input.
    /// </summary>
    public HoElectricTrainStepper.StepObservation AdvanceOneStep()
    {
        var track = _track.SampleAtRouteDistance(State.DistanceMetres);
        track.Validate();
        var observation = HoElectricTrainStepper.Advance(
            _locomotive,
            _consist,
            State,
            _command,
            track.SupplyVoltageVolts,
            track.SupplyCurrentLimitAmperes,
            track.GradeRadians,
            _fixedStepSeconds);
        State = observation.State;
        LastObservation = observation;
        return observation;
    }
}
#endif
