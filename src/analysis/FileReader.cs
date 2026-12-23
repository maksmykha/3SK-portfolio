using System.Buffers.Binary;
using _3SK.DATA_CONTROL;

namespace _3SK.ANALYSIS;

public static class FileReader
{
    private const ushort PcmFormat = 1;
    private const ushort IeeeFloatFormat = 3;
    private const ushort ExtensibleFormat = 0xfffe;

    private static readonly Guid PcmSubFormat = new("00000001-0000-0010-8000-00aa00389b71");
    private static readonly Guid IeeeFloatSubFormat = new("00000003-0000-0010-8000-00aa00389b71");

    public static (double[] RawAudioData, uint SampleRate) ReadRawAudioData(FileIdentifier file) =>
        ReadRawAudioData(file, maxDuration: null);

    internal static (double[] RawAudioData, uint SampleRate) ReadRawAudioData(FileIdentifier file, TimeSpan? maxDuration)
    {
        ArgumentNullException.ThrowIfNull(file);
        ArgumentException.ThrowIfNullOrWhiteSpace(file.FullPath);
        if (!Path.IsPathFullyQualified(file.FullPath))
        {
            throw new ArgumentException("The file identifier must contain an absolute path.", nameof(file));
        }

        // MP3 (auch als .wav umbenannte) hat einen eigenen Leser, alles andere wird als WAV gelesen
        if (Mp3AudioReader.HasMp3Content(file.FullPath))
        {
            return Mp3AudioReader.Read(file.FullPath, maxDuration);
        }

        using var stream = new FileStream(file.FullPath, FileMode.Open, FileAccess.Read, FileShare.Read);
        Span<byte> header = stackalloc byte[12];
        stream.ReadExactly(header);
        if (!header[..4].SequenceEqual("RIFF"u8) || !header[8..].SequenceEqual("WAVE"u8))
        {
            throw new InvalidDataException("The file is not a RIFF/WAVE audio file.");
        }

        uint riffSize = BinaryPrimitives.ReadUInt32LittleEndian(header[4..8]);
        if (riffSize < 4)
        {
            throw new InvalidDataException("The RIFF/WAVE file has an invalid size.");
        }

        // Viele Sample-Packs haben eine zu große RIFF-Größe (z. B. abgeschnittene Downloads). Gelesen wird dann,
        // was tatsächlich in der Datei steht, wie es auch DAWs und der Windows-Player machen.
        long riffEnd = Math.Min(8L + riffSize, stream.Length);

        WaveFormat? format = null;
        long dataOffset = -1;
        uint dataSize = 0;
        Span<byte> chunkHeader = stackalloc byte[8];

        while (stream.Position < riffEnd)
        {
            if (riffEnd - stream.Position < 8)
            {
                // Reste hinter den Audiodaten stören nicht
                if (format is not null && dataOffset >= 0)
                {
                    break;
                }

                throw new InvalidDataException("The RIFF/WAVE file contains an incomplete chunk header.");
            }

            stream.ReadExactly(chunkHeader);
            uint chunkSize = BinaryPrimitives.ReadUInt32LittleEndian(chunkHeader[4..]);
            long chunkStart = stream.Position;
            long chunkEnd = chunkStart + chunkSize;
            if (chunkEnd > riffEnd)
            {
                // Abgeschnittene Audiodaten: so viel nehmen, wie da ist
                if (chunkHeader[..4].SequenceEqual("data"u8) && dataOffset < 0)
                {
                    dataOffset = chunkStart;
                    dataSize = (uint)(riffEnd - chunkStart);
                    break;
                }

                // Kaputte Zusatz-Chunks hinter den Audiodaten (oft ein fehlendes Füllbyte nach einem Chunk
                // ungerader Länge, danach ist alles verschoben) werden nicht gebraucht
                if (format is not null && dataOffset >= 0)
                {
                    break;
                }

                throw new InvalidDataException("A RIFF/WAVE chunk extends beyond the file.");
            }

            if (chunkHeader[..4].SequenceEqual("fmt "u8) && format is null)
            {
                format = ReadFormat(stream, chunkSize);
            }
            else if (chunkHeader[..4].SequenceEqual("data"u8) && dataOffset < 0)
            {
                dataOffset = chunkStart;
                dataSize = chunkSize;
            }

            long nextChunk = chunkEnd + (chunkSize & 1);
            if (nextChunk > riffEnd && chunkEnd == riffEnd)
            {
                nextChunk = riffEnd;
            }
            if (nextChunk > riffEnd)
            {
                if (format is not null && dataOffset >= 0)
                {
                    break;
                }

                throw new InvalidDataException("A RIFF/WAVE chunk has an invalid padding byte.");
            }

            stream.Position = nextChunk;
        }

        if (format is null || dataOffset < 0)
        {
            throw new InvalidDataException("The RIFF/WAVE file must contain both format and data chunks.");
        }

        ValidateFormat(format.Value);
        int bytesPerSample = format.Value.BitsPerSample / 8;
        if (format.Value.BlockAlign != format.Value.Channels * bytesPerSample)
        {
            throw new InvalidDataException("The WAV block alignment does not match its format.");
        }
        // Ein angefangener letzter Frame (abgeschnittene Datei) wird weggelassen
        long frameCount = dataSize / format.Value.BlockAlign;
        if (maxDuration is { } limit)
        {
            frameCount = Math.Min(frameCount, (long)(format.Value.SampleRate * limit.TotalSeconds));
        }
        if (frameCount > int.MaxValue)
        {
            throw new InvalidDataException("The WAV file contains too many audio frames to process.");
        }

        var audioData = new double[(int)frameCount];
        stream.Position = dataOffset;

        // Ein wiederverwendeter Block mit ganzen Frames bündelt Stream-Zugriffe. AsSpan und Slice
        // zeigen auf Ausschnitte desselben Puffers, sodass beim Dekodieren kein Array pro Frame oder Kanal entsteht.
        int blockAlign = format.Value.BlockAlign;
        int framesPerBlock = Math.Max(1, 64 * 1024 / blockAlign);
        var block = new byte[framesPerBlock * blockAlign];
        for (int blockStart = 0; blockStart < audioData.Length; blockStart += framesPerBlock)
        {
            int framesInBlock = Math.Min(framesPerBlock, audioData.Length - blockStart);
            stream.ReadExactly(block.AsSpan(0, framesInBlock * blockAlign));
            for (int frameIndex = 0; frameIndex < framesInBlock; frameIndex++)
            {
                var frame = block.AsSpan(frameIndex * blockAlign, blockAlign);
                double monoSample = 0;
                for (int channel = 0; channel < format.Value.Channels; channel++)
                {
                    monoSample += DecodeSample(frame.Slice(channel * bytesPerSample, bytesPerSample), format.Value);
                }

                audioData[blockStart + frameIndex] = monoSample / format.Value.Channels;
            }
        }

        return (audioData, format.Value.SampleRate);
    }

    private static WaveFormat ReadFormat(Stream stream, uint chunkSize)
    {
        if (chunkSize < 16)
        {
            throw new InvalidDataException("The WAV format chunk is too short.");
        }

        Span<byte> formatBytes = stackalloc byte[40];
        int bytesToRead = (int)Math.Min(chunkSize, (uint)formatBytes.Length);
        stream.ReadExactly(formatBytes[..bytesToRead]);

        ushort formatTag = BinaryPrimitives.ReadUInt16LittleEndian(formatBytes);
        ushort channels = BinaryPrimitives.ReadUInt16LittleEndian(formatBytes[2..]);
        uint sampleRate = BinaryPrimitives.ReadUInt32LittleEndian(formatBytes[4..]);
        uint byteRate = BinaryPrimitives.ReadUInt32LittleEndian(formatBytes[8..]);
        ushort blockAlign = BinaryPrimitives.ReadUInt16LittleEndian(formatBytes[12..]);
        ushort bitsPerSample = BinaryPrimitives.ReadUInt16LittleEndian(formatBytes[14..]);

        if (formatTag == ExtensibleFormat)
        {
            if (chunkSize < 40 ||
                BinaryPrimitives.ReadUInt16LittleEndian(formatBytes[16..]) < 22)
            {
                throw new InvalidDataException("The extensible WAV format chunk is incomplete.");
            }

            ushort validBitsPerSample = BinaryPrimitives.ReadUInt16LittleEndian(formatBytes[18..]);
            Guid subFormat = new(formatBytes[24..40]);
            formatTag = subFormat == PcmSubFormat ? PcmFormat
                : subFormat == IeeeFloatSubFormat ? IeeeFloatFormat
                : throw new NotSupportedException("The WAV subformat is not supported.");

            if (validBitsPerSample != bitsPerSample)
            {
                throw new NotSupportedException("WAV formats with differing valid and container bit depths are not supported.");
            }
        }

        if (sampleRate == 0 || channels == 0 || blockAlign == 0)
        {
            throw new InvalidDataException("The WAV format contains an invalid sample rate, channel count, or block alignment.");
        }
        if ((ulong)sampleRate * blockAlign != byteRate)
        {
            throw new InvalidDataException("The WAV byte rate does not match its format.");
        }

        return new WaveFormat(formatTag, channels, sampleRate, blockAlign, bitsPerSample);
    }

    private static void ValidateFormat(WaveFormat format)
    {
        if (format.FormatTag == PcmFormat && format.BitsPerSample is 8 or 16 or 24 or 32)
        {
            return;
        }
        if (format.FormatTag == IeeeFloatFormat && format.BitsPerSample is 32 or 64)
        {
            return;
        }

        throw new NotSupportedException(
            $"WAV encoding {format.FormatTag} with {format.BitsPerSample} bits per sample is not supported.");
    }

    private static double DecodeSample(ReadOnlySpan<byte> sample, WaveFormat format)
    {
        if (format.FormatTag == IeeeFloatFormat)
        {
            double value = format.BitsPerSample == 32
                ? BitConverter.Int32BitsToSingle(BinaryPrimitives.ReadInt32LittleEndian(sample))
                : BitConverter.Int64BitsToDouble(BinaryPrimitives.ReadInt64LittleEndian(sample));
            if (!double.IsFinite(value))
            {
                throw new InvalidDataException("The WAV file contains a non-finite floating-point sample.");
            }

            return Math.Clamp(value, -1.0, 1.0);
        }

        return format.BitsPerSample switch
        {
            8 => (sample[0] - 128) / 128.0,
            16 => BinaryPrimitives.ReadInt16LittleEndian(sample) / 32768.0,
            24 => DecodePcm24(sample) / 8388608.0,
            32 => BinaryPrimitives.ReadInt32LittleEndian(sample) / 2147483648.0,
            _ => throw new NotSupportedException($"PCM with {format.BitsPerSample} bits per sample is not supported."),
        };
    }

    private static int DecodePcm24(ReadOnlySpan<byte> sample)
    {
        int value = sample[0] | (sample[1] << 8) | (sample[2] << 16);
        return (value & 0x800000) == 0 ? value : value | unchecked((int)0xff000000);
    }

    private readonly record struct WaveFormat(
        ushort FormatTag,
        ushort Channels,
        uint SampleRate,
        ushort BlockAlign,
        ushort BitsPerSample);
}
