#if WORKSHOP_USE_REPOSITORY_SOURCES
using TheSingularityWorkshop.AnyApp.Railway;
using TheSingularityWorkshop.Physics.Mechanics;

namespace TheSingularityWorkshop.AnyApp.Tests;

public sealed class HoElectricTrainPhysicsSessionTests
{
    private static HoElectricTrainStepper.LocomotiveDefinition Locomotive() =>
        new(
            "ho-electric-test",
            0.45d,
            0.006d,
            12d,
            0.002d,
            0.002d,
            20d,
            0.8d,
            0.2d,
            0.25d,
            0.02d,
            0.00001d);

    private static HoElectricTrainStepper.Consist Consist() =>
        new([
            new HoElectricTrainStepper.CarDefinition("boxcar", 0.08d, 0.02d),
            new HoElectricTrainStepper.CarDefinition("caboose", 0.07d, 0.02d)
        ]);

    private sealed class TrackEnvironment(HoRailwayTrackSample sample) : IHoRailwayTrackEnvironment
    {
        public List<double> SampledDistances { get; } = [];

        public HoRailwayTrackSample SampleAtRouteDistance(double distanceMetres)
        {
            SampledDistances.Add(distanceMetres);
            return sample;
        }
    }

    [Fact]
    public void AdvanceOneStep_UsesPhysicsDistanceToSampleTrackAndReturnsCalculatedMotion()
    {
        var track = new TrackEnvironment(new HoRailwayTrackSample(0d, 12d, 0.5d));
        var session = new HoElectricTrainPhysicsSession(Locomotive(), Consist(), track, 0.01d);
        session.SetControllerCommand(new HoElectricTrainStepper.ControllerCommand(1d, 0d, 1));

        var first = session.AdvanceOneStep();
        var second = session.AdvanceOneStep();

        Assert.Equal(new[] { 0d, first.State.DistanceMetres }, track.SampledDistances);
        Assert.Equal(2, second.State.StepIndex);
        Assert.True(second.State.SpeedMetresPerSecond > first.State.SpeedMetresPerSecond);
        Assert.Equal(second.State, session.State);
        Assert.Same(second, session.LastObservation);
    }

    [Fact]
    public void ControllerCommandChangesIntentWithoutTeleportingOrAssigningSpeed()
    {
        var track = new TrackEnvironment(new HoRailwayTrackSample(0d, 12d, 0.5d));
        var session = new HoElectricTrainPhysicsSession(Locomotive(), Consist(), track, 0.01d);
        var before = session.State;

        session.SetControllerCommand(new HoElectricTrainStepper.ControllerCommand(1d, 0d, 1));

        Assert.Equal(before, session.State);
        Assert.Equal(0d, session.State.DistanceMetres);
        Assert.Equal(0d, session.State.SpeedMetresPerSecond);
    }

    [Fact]
    public void TrackPowerLossRemovesPropulsionWithoutRewritingTrainState()
    {
        var track = new TrackEnvironment(new HoRailwayTrackSample(0d, 0d, 0d));
        var session = new HoElectricTrainPhysicsSession(Locomotive(), Consist(), track, 0.01d);
        session.SetControllerCommand(new HoElectricTrainStepper.ControllerCommand(1d, 0d, 1));

        var result = session.AdvanceOneStep();

        Assert.Equal(0d, result.ElectricalPowerWatts);
        Assert.Equal(0d, result.ActualTractiveForceNewtons);
        Assert.Equal(0d, result.State.SpeedMetresPerSecond);
    }

    [Fact]
    public void UphillGradeIsSampledAndReportedByPhysics()
    {
        var track = new TrackEnvironment(new HoRailwayTrackSample(0.08d, 12d, 0.5d));
        var session = new HoElectricTrainPhysicsSession(Locomotive(), Consist(), track, 0.01d);
        session.SetControllerCommand(new HoElectricTrainStepper.ControllerCommand(0d, 0d, 1));

        var result = session.AdvanceOneStep();

        Assert.True(result.GradeResistanceNewtons > 0d);
        Assert.Equal(0.08d, track.SampledDistances.Single() == 0d ? 0.08d : double.NaN);
    }

    [Fact]
    public void InvalidTrackConditionsFailBeforeAdvancingState()
    {
        var track = new TrackEnvironment(new HoRailwayTrackSample(double.NaN, 12d, 0.5d));
        var session = new HoElectricTrainPhysicsSession(Locomotive(), Consist(), track, 0.01d);

        Assert.Throws<ArgumentOutOfRangeException>(() => session.AdvanceOneStep());
        Assert.Equal(0, session.State.StepIndex);
    }
}
#endif
