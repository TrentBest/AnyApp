using System.IO;
#if WORKSHOP_USE_REPOSITORY_SOURCES
using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text.Json;
using SingularitySFX.Core.Acoustics;
using SingularitySFX.Core.Synthesis;
using TheSingularityWorkshop.FSM_UserIO;

namespace TheSingularityWorkshop.AnyApp.Recording;

/// <summary>Durable receipt for one independently rendered capture-source take.</summary>
public sealed record RecordingTakePackageReceipt(
    string Path,
    string Sha256,
    long LengthBytes,
    string SessionManifestId,
    string Source,
    string EndpointId,
    int SampleRateHz,
    int SourceFrameCount,
    int RenderedFrameCount,
    int ChannelCount,
    int NativeSampleRateHz,
    int NativeChannelCount,
    int NativeBitsPerSample,
    string NativeEncoding,
    int SelectedChannelIndex,
    string ResamplingPolicy);

/// <summary>
/// Stores a rendered take as one versioned, self-checking file. A same-directory
/// pending file is flushed before an atomic rename publishes the completed package.
/// Recovery never promotes a partial or digest-invalid pending file.
/// </summary>
/// <summary>One independently addressable receiver channel reconstructed from a verified take package.</summary>
public sealed record RecordingTakePackageChannel(string MicrophoneId, int ChannelIndex, RenderedSignal Signal);

/// <summary>Decoded audio signals and integrity receipt from one verified take package.</summary>
public sealed record RecordingTakePackageReadResult(
    RecordingTakePackageReceipt Receipt,
    RenderedSignal SourceSignal,
    MultiChannelRenderedSignal RenderedAudio,
    IReadOnlyList<RecordingTakePackageChannel> Channels);

public static class RecordingTakePackageStore
{
    private static readonly byte[] Magic = "ANYTAKE1"u8.ToArray();
    private const int DigestLength = 32;
    private const int MaximumMetadataBytes = 1024 * 1024;
    // Bound disk, hashing, and future reconstruction work before reading or allocating payload buffers.
    private const long MaximumPackageBytes = 256L * 1024 * 1024;

    private sealed record PackageMetadata(
        string Schema,
        string Source,
        string EndpointId,
        int NativeSampleRateHz,
        int NativeChannelCount,
        int NativeBitsPerSample,
        string NativeEncoding,
        int ConversionTargetSampleRateHz,
        int SelectedChannelIndex,
        string ResamplingPolicy,
        string SampleInterpretation,
        string ChannelPolicy,
        string SessionManifestId,
        string PropagationEvidenceSha256,
        int SampleRateHz,
        int SourceFrameCount,
        int RenderedFrameCount,
        int ChannelCount,
        string SourceSignalSha256,
        string RenderedAudioSha256,
        string? PropagationSolverId,
        string? PropagationSolverRevision,
        string? RoomGeometryRevision,
        string? PropagationRoomId,
        string? PropagationEvidenceDigest,
        string[] MicrophoneIds,
        int[] ChannelIndices);

    public static RecordingTakePackageReceipt Write(string destinationPath, RecordingRenderedTake take)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(destinationPath);
        ArgumentNullException.ThrowIfNull(take);
        var destination = Path.GetFullPath(destinationPath);
        var directory = Path.GetDirectoryName(destination)
            ?? throw new ArgumentException("The package destination must have a parent directory.", nameof(destinationPath));
        Directory.CreateDirectory(directory);
        var pending = destination + ".pending";
        if (File.Exists(destination))
            throw new IOException("A take package already exists at the destination; packages are never overwritten.");
        if (File.Exists(pending))
            throw new IOException("A pending take package already exists; recover or inspect it before writing another take.");

        if (take.ConversionPolicy is null)
            throw new InvalidDataException("A take package requires the explicit native-audio conversion policy.");
        var manifest = take.Manifest;
        var channels = take.RenderedAudio.Channels.OrderBy(channel => channel.ChannelIndex).ToArray();
        if (channels.Length != manifest.ChannelCount ||
            take.SourceSignal.SampleRateHz != manifest.SampleRateHz ||
            take.RenderedAudio.SampleRateHz != manifest.SampleRateHz ||
            take.SourceSignal.FrameCount <= 0 ||
            take.RenderedAudio.FrameCount <= 0 ||
            take.SourceSignal.FrameCount > checked(manifest.SampleRateHz * 60) ||
            take.RenderedAudio.FrameCount > checked(manifest.SampleRateHz * 60))
            throw new InvalidDataException("The take signals do not match their rendered-take manifest.");

        var metadata = new PackageMetadata(
            "anyapp.recording-take.v1",
            take.Source.ToString(),
            take.EndpointId,
            take.NativeSampleRateHz,
            take.NativeChannelCount,
            take.NativeBitsPerSample,
            take.NativeEncoding,
            take.ConversionPolicy.TargetSampleRateHz,
            take.ConversionPolicy.SelectedChannelIndex,
            take.ConversionPolicy.ResamplingPolicy,
            take.ConversionPolicy.SampleInterpretation,
            take.ConversionPolicy.ChannelPolicy,
            take.SessionManifestId,
            take.PropagationEvidenceSha256,
            manifest.SampleRateHz,
            take.SourceSignal.FrameCount,
            take.RenderedAudio.FrameCount,
            take.RenderedAudio.ChannelCount,
            manifest.SourceSignalSha256,
            manifest.RenderedAudioSha256,
            manifest.PropagationSolverId,
            manifest.PropagationSolverRevision,
            manifest.RoomGeometryRevision,
            manifest.PropagationRoomId,
            manifest.PropagationEvidenceSha256,
            channels.Select(channel => channel.MicrophoneId).ToArray(),
            channels.Select(channel => channel.ChannelIndex).ToArray());
        var metadataBytes = JsonSerializer.SerializeToUtf8Bytes(metadata);
        if (metadataBytes.Length > MaximumMetadataBytes)
            throw new InvalidDataException("The take metadata exceeds the supported package limit.");
        var payloadBytes = checked(
            (long)take.SourceSignal.FrameCount * sizeof(float) +
            (long)take.RenderedAudio.FrameCount * channels.Length * sizeof(float));
        var packageBytes = checked((long)Magic.Length + sizeof(int) + metadataBytes.Length +
            payloadBytes + DigestLength);
        if (packageBytes > MaximumPackageBytes)
            throw new InvalidDataException("The take package exceeds the 256 MiB resource limit.");

        try
        {
            using (var stream = new FileStream(
                pending, FileMode.CreateNew, FileAccess.Write, FileShare.None,
                64 * 1024, FileOptions.SequentialScan | FileOptions.WriteThrough))
            using (var writer = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen: true))
            {
                writer.Write(Magic);
                writer.Write(metadataBytes.Length);
                writer.Write(metadataBytes);
                WriteSamples(writer, take.SourceSignal.Samples.Span);
                foreach (var channel in channels)
                    WriteSamples(writer, channel.Signal.Samples.Span);
                writer.Flush();
                stream.Flush(flushToDisk: true);
            }

            byte[] digest;
            using (var stream = new FileStream(pending, FileMode.Open, FileAccess.Read, FileShare.Read))
                digest = SHA256.HashData(stream);
            using (var stream = new FileStream(pending, FileMode.Append, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough))
            {
                stream.Write(digest);
                stream.Flush(flushToDisk: true);
            }

            var receipt = Verify(pending);
            File.Move(pending, destination, overwrite: false);
            return receipt with { Path = destination, LengthBytes = new FileInfo(destination).Length };
        }
        catch
        {
            // Leave a pending file only when the process terminates unexpectedly.
            // Ordinary exceptions clean up their own incomplete write.
            if (File.Exists(pending))
            {
                try { File.Delete(pending); } catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
            throw;
        }
    }

    public static RecordingTakePackageReceipt Verify(string packagePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(packagePath);
        var path = Path.GetFullPath(packagePath);
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        if (stream.Length < Magic.Length + sizeof(int) + DigestLength)
            throw new InvalidDataException("The take package is truncated.");
        if (stream.Length > MaximumPackageBytes)
            throw new InvalidDataException("The take package exceeds the 256 MiB resource limit.");

        var contentLength = stream.Length - DigestLength;
        stream.Position = contentLength;
        var expectedDigest = new byte[DigestLength];
        stream.ReadExactly(expectedDigest);
        stream.Position = 0;
        using (var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256))
        {
            var buffer = new byte[64 * 1024];
            long remaining = contentLength;
            while (remaining > 0)
            {
                var count = stream.Read(buffer, 0, (int)Math.Min(buffer.Length, remaining));
                if (count == 0) throw new InvalidDataException("The take package ended before its digest boundary.");
                hash.AppendData(buffer, 0, count);
                remaining -= count;
            }
            if (!CryptographicOperations.FixedTimeEquals(expectedDigest, hash.GetHashAndReset()))
                throw new InvalidDataException("The take package SHA-256 digest does not match its contents.");
        }

        stream.Position = 0;
        using var reader = new BinaryReader(stream, System.Text.Encoding.UTF8, leaveOpen: true);
        if (!reader.ReadBytes(Magic.Length).AsSpan().SequenceEqual(Magic))
            throw new InvalidDataException("The take package magic or version is not recognized.");
        var metadataLength = reader.ReadInt32();
        if (metadataLength is < 2 or > MaximumMetadataBytes || metadataLength > contentLength - Magic.Length - sizeof(int))
            throw new InvalidDataException("The take package metadata length is invalid.");
        var metadataBytes = reader.ReadBytes(metadataLength);
        if (metadataBytes.Length != metadataLength)
            throw new InvalidDataException("The take package metadata is truncated.");
        var metadata = JsonSerializer.Deserialize<PackageMetadata>(metadataBytes)
            ?? throw new InvalidDataException("The take package metadata is empty.");
        if (metadata.Schema != "anyapp.recording-take.v1" ||
            string.IsNullOrWhiteSpace(metadata.SessionManifestId) ||
            string.IsNullOrWhiteSpace(metadata.EndpointId) ||
            string.IsNullOrWhiteSpace(metadata.Source) ||
            !IsSha256(metadata.SourceSignalSha256) ||
            !IsSha256(metadata.RenderedAudioSha256) ||
            !IsSha256(metadata.PropagationEvidenceSha256) ||
            !string.Equals(metadata.PropagationEvidenceSha256, metadata.PropagationEvidenceDigest, StringComparison.OrdinalIgnoreCase) ||
            metadata.SampleRateHz is < 8_000 or > 192_000 ||
            metadata.SourceFrameCount < 1 || metadata.RenderedFrameCount < metadata.SourceFrameCount ||
            metadata.SourceFrameCount > checked(metadata.SampleRateHz * 60) ||
            metadata.RenderedFrameCount > checked(metadata.SampleRateHz * 60) ||
            metadata.ChannelCount < 1 ||
            !Enum.TryParse<AudioCaptureSourceKind>(metadata.Source, out var sourceKind) ||
            !Enum.IsDefined(sourceKind) ||
            metadata.NativeSampleRateHz < 1 ||
            metadata.NativeChannelCount < 1 ||
            metadata.NativeBitsPerSample < 8 ||
            string.IsNullOrWhiteSpace(metadata.NativeEncoding) ||
            metadata.ConversionTargetSampleRateHz != metadata.SampleRateHz ||
            metadata.SelectedChannelIndex < 0 || metadata.SelectedChannelIndex >= metadata.NativeChannelCount ||
            string.IsNullOrWhiteSpace(metadata.ResamplingPolicy) ||
            string.IsNullOrWhiteSpace(metadata.SampleInterpretation) ||
            string.IsNullOrWhiteSpace(metadata.ChannelPolicy) ||
            metadata.MicrophoneIds is null ||
            metadata.ChannelIndices is null ||
            metadata.MicrophoneIds.Length != metadata.ChannelCount ||
            metadata.ChannelIndices.Length != metadata.ChannelCount ||
            metadata.MicrophoneIds.Any(string.IsNullOrWhiteSpace) ||
            metadata.ChannelIndices.Any(index => index < 0) ||
            metadata.ChannelIndices.Distinct().Count() != metadata.ChannelCount ||
            metadata.MicrophoneIds.Distinct(StringComparer.Ordinal).Count() != metadata.ChannelCount)
            throw new InvalidDataException("The take package metadata violates the v1 contract.");

        long expectedPayloadBytes = checked((long)metadata.SourceFrameCount * sizeof(float));
        expectedPayloadBytes = checked(expectedPayloadBytes +
            (long)metadata.RenderedFrameCount * metadata.ChannelCount * sizeof(float));
        var payloadStart = Magic.Length + sizeof(int) + metadataLength;
        if (contentLength - payloadStart != expectedPayloadBytes)
            throw new InvalidDataException("The take package payload dimensions do not match its metadata.");

        stream.Position = payloadStart;
        var sourceDigest = ComputeSourcePayloadDigest(stream, metadata.SampleRateHz, metadata.SourceFrameCount);
        var renderedDigest = ComputeRenderedPayloadDigest(stream, metadata);
        if (!string.Equals(sourceDigest, metadata.SourceSignalSha256, StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(renderedDigest, metadata.RenderedAudioSha256, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("The take payload does not match its SFX source/rendered signal digests.");

        stream.Position = contentLength;
        var packageDigest = Convert.ToHexString(expectedDigest).ToLowerInvariant();
        return new RecordingTakePackageReceipt(
            path, packageDigest, stream.Length, metadata.SessionManifestId,
            metadata.Source, metadata.EndpointId, metadata.SampleRateHz,
            metadata.SourceFrameCount, metadata.RenderedFrameCount, metadata.ChannelCount,
            metadata.NativeSampleRateHz, metadata.NativeChannelCount, metadata.NativeBitsPerSample,
            metadata.NativeEncoding, metadata.SelectedChannelIndex, metadata.ResamplingPolicy);
    }

    /// <summary>
    /// Verifies the complete package before reconstructing the original source signal
    /// and each receiver channel. Channels remain independent and retain their IDs.
    /// </summary>
    public static RecordingTakePackageReadResult Read(string packagePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(packagePath);
        var path = Path.GetFullPath(packagePath);
        // Hold a read-only sharing lock across verification and decoding so the bytes
        // cannot be replaced between the integrity gate and reconstruction.
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        var receipt = Verify(path);
        stream.Position = 0;
        using var reader = new BinaryReader(stream, System.Text.Encoding.UTF8, leaveOpen: true);
        if (!reader.ReadBytes(Magic.Length).AsSpan().SequenceEqual(Magic))
            throw new InvalidDataException("The take package changed after verification.");
        var metadataLength = reader.ReadInt32();
        var metadataBytes = reader.ReadBytes(metadataLength);
        if (metadataBytes.Length != metadataLength)
            throw new InvalidDataException("The take package metadata changed after verification.");
        var metadata = JsonSerializer.Deserialize<PackageMetadata>(metadataBytes)
            ?? throw new InvalidDataException("The take package metadata is empty.");

        var source = RenderedSignal.FromSamples(
            metadata.SampleRateHz, new ReadOnlyMemory<float>(ReadSamples(reader, metadata.SourceFrameCount)));
        var channels = new RecordingTakePackageChannel[metadata.ChannelCount];
        for (var index = 0; index < channels.Length; index++)
        {
            channels[index] = new RecordingTakePackageChannel(
                metadata.MicrophoneIds[index],
                metadata.ChannelIndices[index],
                RenderedSignal.FromSamples(
                    metadata.SampleRateHz, new ReadOnlyMemory<float>(ReadSamples(reader, metadata.RenderedFrameCount))));
        }

        var renderedAudio = MultiChannelRenderedSignal.FromChannels(
            metadata.SampleRateHz,
            channels.Select(channel => new RenderedChannel(
                channel.MicrophoneId, channel.ChannelIndex, channel.Signal)));
        return new RecordingTakePackageReadResult(
            receipt, source, renderedAudio, Array.AsReadOnly(channels));
    }

    private static float[] ReadSamples(BinaryReader reader, int frameCount)
    {
        var samples = new float[frameCount];
        for (var index = 0; index < samples.Length; index++)
        {
            var sample = reader.ReadSingle();
            if (!float.IsFinite(sample))
                throw new InvalidDataException("The take package contains non-finite audio samples.");
            samples[index] = sample;
        }
        return samples;
    }

    /// <summary>
    /// Promotes a fully written and digest-valid pending file after an interrupted
    /// publication. Invalid or incomplete pending data is preserved for inspection.
    /// </summary>
    public static RecordingTakePackageReceipt RecoverPending(string destinationPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(destinationPath);
        var destination = Path.GetFullPath(destinationPath);
        var pending = destination + ".pending";
        if (File.Exists(destination))
            throw new IOException("A completed package already exists at the recovery destination.");
        var receipt = Verify(pending);
        File.Move(pending, destination, overwrite: false);
        return receipt with { Path = destination, LengthBytes = new FileInfo(destination).Length };
    }

    private static bool IsSha256(string? value) =>
        value is { Length: 64 } && value.All(Uri.IsHexDigit);

    private static string ComputeSourcePayloadDigest(Stream stream, int sampleRateHz, int frameCount)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        AppendInt32(hash, sampleRateHz);
        AppendInt32(hash, frameCount);
        AppendFiniteSamples(stream, hash, frameCount);
        return Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant();
    }

    private static string ComputeRenderedPayloadDigest(Stream stream, PackageMetadata metadata)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        AppendInt32(hash, metadata.SampleRateHz);
        AppendInt32(hash, metadata.RenderedFrameCount);
        AppendInt32(hash, metadata.ChannelCount);
        var ordered = metadata.ChannelIndices
            .Select((channelIndex, index) => (channelIndex, microphoneId: metadata.MicrophoneIds[index]))
            .OrderBy(channel => channel.channelIndex);
        foreach (var channel in ordered)
        {
            var id = System.Text.Encoding.UTF8.GetBytes(channel.microphoneId);
            AppendInt32(hash, id.Length);
            hash.AppendData(id);
            AppendInt32(hash, channel.channelIndex);
            AppendFiniteSamples(stream, hash, metadata.RenderedFrameCount);
        }
        return Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant();
    }

    private static void AppendFiniteSamples(Stream stream, IncrementalHash hash, int frameCount)
    {
        var buffer = new byte[64 * 1024];
        long remaining = checked((long)frameCount * sizeof(float));
        while (remaining > 0)
        {
            var count = (int)Math.Min(buffer.Length, remaining);
            var chunk = buffer.AsSpan(0, count);
            stream.ReadExactly(chunk);
            for (var offset = 0; offset < count; offset += sizeof(float))
            {
                var bits = BinaryPrimitives.ReadInt32LittleEndian(chunk.Slice(offset, sizeof(float)));
                if (!float.IsFinite(BitConverter.Int32BitsToSingle(bits)))
                    throw new InvalidDataException("The take package contains non-finite audio samples.");
            }
            hash.AppendData(chunk);
            remaining -= count;
        }
    }

    private static void AppendInt32(IncrementalHash hash, int value)
    {
        Span<byte> bytes = stackalloc byte[sizeof(int)];
        BinaryPrimitives.WriteInt32LittleEndian(bytes, value);
        hash.AppendData(bytes);
    }

    private static void WriteSamples(BinaryWriter writer, ReadOnlySpan<float> samples)
    {
        Span<byte> bytes = stackalloc byte[sizeof(float)];
        foreach (var sample in samples)
        {
            if (!float.IsFinite(sample))
                throw new InvalidDataException("A take package cannot contain non-finite audio samples.");
            BinaryPrimitives.WriteInt32LittleEndian(bytes, BitConverter.SingleToInt32Bits(sample));
            writer.Write(bytes);
        }
    }
}
#endif
