#if WORKSHOP_USE_REPOSITORY_SOURCES
using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using SingularitySFX.Core.Acoustics;
using SingularitySFX.Core.Synthesis;
using TheSingularityWorkshop.AnyApp.Recording;
using TheSingularityWorkshop.FSM_UserIO;
using TheSingularityWorkshop.Physics.Acoustics;
using Xunit;

namespace TheSingularityWorkshop.AnyApp.Tests;

public sealed class RecordingTakePackageStoreTests
{
    [Fact]
    public void Write_CreatesAtomicPackageThatVerifiesAndRetainsSourceIdentity()
    {
        var root = CreateTemporaryDirectory();
        try
        {
            var destination = Path.Combine(root, "episode.take");
            var take = CreateTake();

            var receipt = RecordingTakePackageStore.Write(destination, take);

            Assert.True(File.Exists(destination));
            Assert.False(File.Exists(destination + ".pending"));
            Assert.Equal(destination, receipt.Path);
            Assert.Equal(take.SessionManifestId, receipt.SessionManifestId);
            Assert.Equal(take.EndpointId, receipt.EndpointId);
            Assert.Equal(take.Source.ToString(), receipt.Source);
            Assert.Equal(take.Manifest.SampleRateHz, receipt.SampleRateHz);
            Assert.Equal(take.SourceSignal.FrameCount, receipt.SourceFrameCount);
            Assert.Equal(take.RenderedAudio.FrameCount, receipt.RenderedFrameCount);
            Assert.Equal(take.RenderedAudio.ChannelCount, receipt.ChannelCount);
            Assert.Equal(48_000, receipt.NativeSampleRateHz);
            Assert.Equal(1, receipt.NativeChannelCount);
            Assert.Equal(32, receipt.NativeBitsPerSample);
            Assert.Equal("IeeeFloat", receipt.NativeEncoding);
            Assert.Equal(0, receipt.SelectedChannelIndex);
            Assert.Equal("reject-rate-mismatch-v1", receipt.ResamplingPolicy);
            Assert.Equal(receipt, RecordingTakePackageStore.Verify(destination));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void Read_ReconstructsVerifiedSourceAndIndependentReceiverChannels()
    {
        var root = CreateTemporaryDirectory();
        try
        {
            var destination = Path.Combine(root, "episode.take");
            var take = CreateTake();
            RecordingTakePackageStore.Write(destination, take);

            var reconstructed = RecordingTakePackageStore.Read(destination);

            Assert.Equal(take.SourceSignal.SampleRateHz, reconstructed.SourceSignal.SampleRateHz);
            Assert.Equal(take.SourceSignal.Samples.ToArray(), reconstructed.SourceSignal.Samples.ToArray());
            Assert.Equal(take.RenderedAudio.ChannelCount, reconstructed.Channels.Count);
            Assert.Equal(take.RenderedAudio.SampleRateHz, reconstructed.RenderedAudio.SampleRateHz);
            Assert.Equal(take.RenderedAudio.FrameCount, reconstructed.RenderedAudio.FrameCount);
            Assert.Equal(take.RenderedAudio.ChannelCount, reconstructed.RenderedAudio.ChannelCount);
            foreach (var expected in take.RenderedAudio.Channels)
            {
                var actual = Assert.Single(reconstructed.Channels, channel => channel.ChannelIndex == expected.ChannelIndex);
                Assert.Equal(expected.MicrophoneId, actual.MicrophoneId);
                Assert.Equal(expected.Signal.SampleRateHz, actual.Signal.SampleRateHz);
                Assert.Equal(expected.Signal.Samples.ToArray(), actual.Signal.Samples.ToArray());
            }
            Assert.Equal(64, reconstructed.Receipt.Sha256.Length);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void Read_RejectsPackageBeforeReconstructionWhenIntegrityFails()
    {
        var root = CreateTemporaryDirectory();
        try
        {
            var destination = Path.Combine(root, "episode.take");
            RecordingTakePackageStore.Write(destination, CreateTake());
            var bytes = File.ReadAllBytes(destination);
            bytes[bytes.Length / 2] ^= 0x10;
            File.WriteAllBytes(destination, bytes);

            Assert.Throws<InvalidDataException>(() => RecordingTakePackageStore.Read(destination));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void Verify_RejectsChangedPackageBytes()
    {
        var root = CreateTemporaryDirectory();
        try
        {
            var destination = Path.Combine(root, "episode.take");
            RecordingTakePackageStore.Write(destination, CreateTake());
            var bytes = File.ReadAllBytes(destination);
            bytes[bytes.Length / 2] ^= 0x40;
            File.WriteAllBytes(destination, bytes);

            Assert.Throws<InvalidDataException>(() => RecordingTakePackageStore.Verify(destination));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void RecoverPending_PromotesOnlyACompleteVerifiedPackage()
    {
        var root = CreateTemporaryDirectory();
        try
        {
            var destination = Path.Combine(root, "episode.take");
            var original = Path.Combine(root, "original.take");
            RecordingTakePackageStore.Write(original, CreateTake());
            File.Move(original, destination + ".pending");

            var recovered = RecordingTakePackageStore.RecoverPending(destination);

            Assert.True(File.Exists(destination));
            Assert.False(File.Exists(destination + ".pending"));
            Assert.Equal(destination, recovered.Path);
            Assert.Equal(recovered, RecordingTakePackageStore.Verify(destination));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void RecoverPending_PreservesAnInvalidPendingPackageForInspection()
    {
        var root = CreateTemporaryDirectory();
        try
        {
            var destination = Path.Combine(root, "episode.take");
            var original = Path.Combine(root, "original.take");
            RecordingTakePackageStore.Write(original, CreateTake());
            File.Move(original, destination + ".pending");
            var bytes = File.ReadAllBytes(destination + ".pending");
            bytes[bytes.Length / 2] ^= 0x20;
            File.WriteAllBytes(destination + ".pending", bytes);

            Assert.Throws<InvalidDataException>(() => RecordingTakePackageStore.RecoverPending(destination));
            Assert.False(File.Exists(destination));
            Assert.True(File.Exists(destination + ".pending"));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void Write_NeverOverwritesAnExistingPackage()
    {
        var root = CreateTemporaryDirectory();
        try
        {
            var destination = Path.Combine(root, "episode.take");
            RecordingTakePackageStore.Write(destination, CreateTake());

            Assert.Throws<IOException>(() => RecordingTakePackageStore.Write(destination, CreateTake()));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }


    [Fact]
    public void Verify_RejectsOversizedPackageBeforeHashingOrParsing()
    {
        var root = CreateTemporaryDirectory();
        try
        {
            var destination = Path.Combine(root, "oversized.take");
            using (var stream = new FileStream(destination, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                stream.SetLength(256L * 1024 * 1024 + 1);

            var exception = Assert.Throws<InvalidDataException>(() =>
                RecordingTakePackageStore.Verify(destination));

            Assert.Contains("256 MiB", exception.Message, StringComparison.Ordinal);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void Read_RejectsTruncatedPackageBeforeReturningSignals()
    {
        var root = CreateTemporaryDirectory();
        try
        {
            var destination = Path.Combine(root, "truncated.take");
            File.WriteAllBytes(destination, new byte[16]);

            Assert.Throws<InvalidDataException>(() => RecordingTakePackageStore.Read(destination));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void Verify_RejectsDuplicateReceiverIdentityWhenOuterDigestIsRecomputed()
    {
        var root = CreateTemporaryDirectory();
        try
        {
            var destination = Path.Combine(root, "duplicate-channel.take");
            RecordingTakePackageStore.Write(destination, CreateTake());
            var bytes = File.ReadAllBytes(destination);

            var metadataLength = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(8, sizeof(int)));
            var metadataStart = 8 + sizeof(int);
            var metadata = JsonNode.Parse(bytes.AsSpan(metadataStart, metadataLength))
                ?? throw new InvalidDataException("Test fixture metadata was empty.");
            var channelIndices = metadata["ChannelIndices"]!.AsArray();
            Assert.Equal(2, channelIndices.Count);
            channelIndices[1] = channelIndices[0]!.GetValue<int>();

            var changedMetadata = Encoding.UTF8.GetBytes(metadata.ToJsonString());
            Assert.Equal(metadataLength, changedMetadata.Length);
            changedMetadata.CopyTo(bytes, metadataStart);

            var contentLength = bytes.Length - 32;
            var digest = SHA256.HashData(bytes.AsSpan(0, contentLength));
            digest.CopyTo(bytes, contentLength);
            File.WriteAllBytes(destination, bytes);

            var exception = Assert.Throws<InvalidDataException>(() =>
                RecordingTakePackageStore.Verify(destination));

            Assert.Contains("v1 contract", exception.Message, StringComparison.Ordinal);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static RecordingRenderedTake CreateTake()
    {
        var provenance = new AcousticDataProvenance(
            "AnyApp durable take test", "1", "MIT", "Synthetic test fixture only", true, true);
        var frame = new AcousticCoordinateFrame("studio-frame-v1", "metre", "+Z", "right");
        var venue = new AcousticVenueProfile(
            "venue-studio", 3, "Illustrative test room", AcousticFidelity.PhysicsModel, frame, provenance);
        var rig = new AcousticMicrophoneRig("rig-stereo",
        [
            new AcousticMicrophone("mic-left", "test", "omnidirectional",
                new AcousticPosition(5d, 5d, 5d), new AcousticPosition(0d, 0d, -1d), 0),
            new AcousticMicrophone("mic-right", "test", "omnidirectional",
                new AcousticPosition(6d, 5d, 5d), new AcousticPosition(0d, 0d, -1d), 1)
        ]);
        var session = new RecordingSessionManifest(
            "session-package-test", 1, "score-r1", "performance-r1",
            new Dictionary<string, string> { ["source-main"] = "source-r1" },
            venue, rig, 48_000, "stereo", 42);
        var request = new AcousticPropagationRequest(
            "source-main", new AcousticPosition(2d, 5d, 5d), 84d, 1d, venue, rig);
        var room = new AcousticRoomBox(
            "studio-room", new AcousticPosition3(0d, 0d, 0d), new AcousticPosition3(20d, 20d, 20d),
            xMinReflectionCoefficient: 0d, xMaxReflectionCoefficient: 0d,
            yMinReflectionCoefficient: 0d, yMaxReflectionCoefficient: 0d,
            zMinReflectionCoefficient: 0d, zMaxReflectionCoefficient: 0d);
        var binding = new AcousticRoomBinding(
            "venue-studio", 3, "studio-frame-v1", "studio-geometry-r7",
            "metre", "+Z", "right", room);
        var evidence = RecordingPhysicsPropagationAdapter.Calculate(request, new TestResolver(binding));
        var signal = RenderedSignal.FromSamples(
            session.SampleRateHz, new ReadOnlyMemory<float>(new float[] { 0.25f, -0.25f, 0.5f, 0f }));
        var policy = new RecordingAudioConversionPolicy(
            session.SampleRateHz, 0, RecordingResamplingMode.RejectRateMismatch);
        var conversion = new RecordingAudioConversionResult(
            session.Id, AudioCaptureSourceKind.Microphone, "mic-endpoint",
            session.SampleRateHz, 1, 32, "IeeeFloat", policy, signal);
        return RecordingTakeRenderer.Render(session, request, conversion, evidence);
    }

    private static string CreateTemporaryDirectory()
    {
        var path = Path.Combine(Path.GetTempPath(), "AnyAppTakeTests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        return path;
    }

    private sealed class TestResolver(AcousticRoomBinding binding) : IAcousticRoomResolver
    {
        public AcousticRoomBinding? Resolve(string venueId, int venueVersion) =>
            binding.VenueId == venueId && binding.VenueVersion == venueVersion ? binding : null;
    }
}
#endif
