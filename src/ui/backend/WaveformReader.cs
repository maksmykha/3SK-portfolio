using System.Buffers.Binary;
using System.Text;

namespace _3SK.UI;

internal static class WaveformReader
{
    private const int BucketCount = 512;
    private const ushort PcmEncoding = 1;
    private const ushort FloatEncoding = 3;
    private const ushort ExtensibleEncoding = 0xFFFE;

    public static WaveformData Read(string path)
    {
        using var stream = File.OpenRead(path);
        using var reader = new BinaryReader(stream, Encoding.ASCII, leaveOpen: true);

        if (ReadFourCc(reader) != "RIFF")
        {
            throw new NotSupportedException("Only RIFF/WAVE samples are supported.");
        }

        var riffSize = reader.ReadUInt32();
        if (ReadFourCc(reader) != "WAVE")
        {
            throw new InvalidDataException("The selected file is not a WAVE sample.");
        }

        var riffEnd = 8L + riffSize;
        if (riffEnd > stream.Length)
        {
            throw new InvalidDataException("The WAVE sample is truncated.");
        }

        WaveFormat? format = null;
        long dataOffset = -1;
        uint dataSize = 0;
        while (stream.Position + 8 <= riffEnd)
        {
            var chunkId = ReadFourCc(reader);
            var chunkSize = reader.ReadUInt32();
            var chunkOffset = stream.Position;
            var chunkEnd = chunkOffset + chunkSize;
            if (chunkEnd > riffEnd)
            {
                throw new InvalidDataException($"The '{chunkId}' WAVE chunk is truncated.");
            }

            if (chunkId == "fmt ")
            {
                format = ReadFormat(reader, chunkSize);
            }
            else if (chunkId == "data" && dataOffset < 0)
            {
                dataOffset = chunkOffset;
                dataSize = chunkSize;
            }

            var nextChunk = chunkEnd + (chunkSize & 1);
            if (nextChunk > riffEnd && chunkEnd != riffEnd)
            {
                throw new InvalidDataException($"The '{chunkId}' WAVE chunk has an invalid size.");
            }

            stream.Position = Math.Min(nextChunk, riffEnd);
        }

        if (format is null || dataOffset < 0)
        {
            throw new InvalidDataException("The WAVE sample is missing its format or audio data.");
        }

        var waveFormat = format.Value;
        var amplitudes = ReadAmplitudes(stream, dataOffset, dataSize, waveFormat);
        var frameCount = dataSize / waveFormat.BlockAlign;
        var duration = TimeSpan.FromSeconds((double)frameCount / waveFormat.SampleRate);
        return new WaveformData(amplitudes, duration);
    }

    private static float[] ReadAmplitudes(
        FileStream stream,
        long dataOffset,
        uint dataSize,
        WaveFormat format)
    {
        if (format.Channels == 0 || format.BlockAlign == 0)
        {
            throw new InvalidDataException("The WAVE sample has an invalid channel or frame size.");
        }

        var bytesPerSample = format.BitsPerSample / 8;
        if (format.BitsPerSample % 8 != 0
            || format.BlockAlign < format.Channels * bytesPerSample)
        {
            throw new InvalidDataException("The WAVE sample has an invalid block alignment.");
        }

        if (format.Encoding == PcmEncoding)
        {
            if (format.BitsPerSample is not (8 or 16 or 24 or 32))
            {
                throw UnsupportedFormat(format);
            }
        }
        else if (format.Encoding == FloatEncoding)
        {
            if (format.BitsPerSample is not (32 or 64))
            {
                throw UnsupportedFormat(format);
            }
        }
        else
        {
            throw UnsupportedFormat(format);
        }

        var frameCount = dataSize / format.BlockAlign;
        if (frameCount == 0)
        {
            throw new InvalidDataException("The WAVE sample contains no audio frames.");
        }

        var bucketCount = (int)Math.Min(BucketCount, frameCount);
        var amplitudes = new float[bucketCount];
        var frame = new byte[format.BlockAlign];
        stream.Position = dataOffset;

        for (long frameIndex = 0; frameIndex < frameCount; frameIndex++)
        {
            stream.ReadExactly(frame);
            var peak = 0d;
            for (var channel = 0; channel < format.Channels; channel++)
            {
                var sampleOffset = channel * bytesPerSample;
                var value = Math.Abs(ReadSample(frame.AsSpan(sampleOffset, bytesPerSample), format));
                peak = Math.Max(peak, value);
            }

            var bucket = (int)(frameIndex * bucketCount / frameCount);
            amplitudes[bucket] = Math.Max(amplitudes[bucket], (float)peak);
        }

        return amplitudes;
    }

    private static double ReadSample(ReadOnlySpan<byte> sample, WaveFormat format) =>
        (format.Encoding, format.BitsPerSample) switch
        {
            (PcmEncoding, 8) => (sample[0] - 128) / 128d,
            (PcmEncoding, 16) =>
                BinaryPrimitives.ReadInt16LittleEndian(sample) / 32768d,
            (PcmEncoding, 24) => ReadPcm24(sample),
            (PcmEncoding, 32) =>
                BinaryPrimitives.ReadInt32LittleEndian(sample) / 2147483648d,
            (FloatEncoding, 32) => NormalizeFloat(
                BitConverter.Int32BitsToSingle(BinaryPrimitives.ReadInt32LittleEndian(sample))),
            (FloatEncoding, 64) => NormalizeFloat(
                BitConverter.Int64BitsToDouble(BinaryPrimitives.ReadInt64LittleEndian(sample))),
            _ => throw UnsupportedFormat(format)
        };

    private static double ReadPcm24(ReadOnlySpan<byte> sample)
    {
        var value = sample[0] | sample[1] << 8 | sample[2] << 16;
        if ((value & 0x800000) != 0)
        {
            value |= unchecked((int)0xFF000000);
        }

        return value / 8388608d;
    }

    private static double NormalizeFloat(double value) =>
        double.IsFinite(value) ? Math.Clamp(Math.Abs(value), 0, 1) : 0;

    private static WaveFormat ReadFormat(BinaryReader reader, uint chunkSize)
    {
        if (chunkSize < 16)
        {
            throw new InvalidDataException("The WAVE format chunk is too short.");
        }

        var formatData = reader.ReadBytes((int)Math.Min(chunkSize, 40u));
        var encoding = BinaryPrimitives.ReadUInt16LittleEndian(formatData.AsSpan(0, 2));
        var channels = BinaryPrimitives.ReadUInt16LittleEndian(formatData.AsSpan(2, 2));
        var sampleRate = BinaryPrimitives.ReadUInt32LittleEndian(formatData.AsSpan(4, 4));
        var blockAlign = BinaryPrimitives.ReadUInt16LittleEndian(formatData.AsSpan(12, 2));
        var bitsPerSample = BinaryPrimitives.ReadUInt16LittleEndian(formatData.AsSpan(14, 2));
        if (sampleRate == 0)
        {
            throw new InvalidDataException("The WAVE sample has an invalid sample rate.");
        }

        if (encoding == ExtensibleEncoding)
        {
            if (chunkSize < 40)
            {
                throw new InvalidDataException("The extensible WAVE format chunk is too short.");
            }

            encoding = BinaryPrimitives.ReadUInt16LittleEndian(formatData.AsSpan(24, 2));
        }

        return new WaveFormat(encoding, channels, sampleRate, blockAlign, bitsPerSample);
    }

    private static string ReadFourCc(BinaryReader reader)
    {
        var bytes = reader.ReadBytes(4);
        if (bytes.Length != 4)
        {
            throw new InvalidDataException("The WAVE sample contains an incomplete chunk header.");
        }

        return Encoding.ASCII.GetString(bytes);
    }

    private static NotSupportedException UnsupportedFormat(WaveFormat format) =>
        new($"WAVE encoding {format.Encoding} with {format.BitsPerSample}-bit samples is not supported.");

    private readonly record struct WaveFormat(
        ushort Encoding,
        ushort Channels,
        uint SampleRate,
        ushort BlockAlign,
        ushort BitsPerSample);
}
