using System.Buffers.Binary;
using System.IO;
using System;

namespace audioDWTvisualisation.Audio;

internal static class WavReader
{
    public static double[] ReadMonoSamples(string path)
    {
        using var stream = File.OpenRead(path);
        using var reader = new BinaryReader(stream);
        if (ReadFourCc(reader) != "RIFF")
            throw new InvalidDataException("Not a RIFF WAV file.");

        reader.ReadUInt32();
        if (ReadFourCc(reader) != "WAVE")
            throw new InvalidDataException("Missing WAVE signature.");

        ushort format = 0;
        ushort channels = 0;
        ushort bitsPerSample = 0;
        ushort blockAlign = 0;
        byte[]? audioData = null;

        while (stream.Position + 8 <= stream.Length)
        {
            var chunkId = ReadFourCc(reader);
            var chunkSize = reader.ReadUInt32();
            var chunkEnd = Math.Min(stream.Length, stream.Position + chunkSize);

            if (chunkId == "fmt ")
            {
                if (chunkSize < 16)
                    throw new InvalidDataException("Invalid WAV format chunk.");

                format = reader.ReadUInt16();
                channels = reader.ReadUInt16();
                reader.ReadUInt32();
                reader.ReadUInt32();
                blockAlign = reader.ReadUInt16();
                bitsPerSample = reader.ReadUInt16();

                if (format == 0xfffe && chunkSize >= 40)
                {
                    stream.Position += 8;
                    format = reader.ReadUInt16();
                }
            }
            else if (chunkId == "data")
            {
                var dataLength = checked((int)(chunkEnd - stream.Position));
                audioData = reader.ReadBytes(dataLength);
            }

            stream.Position = chunkEnd + (chunkSize & 1);
        }

        if (audioData is null || channels == 0 || blockAlign == 0)
            throw new InvalidDataException("WAV is missing audio data or format information.");
        if (format is not (1 or 3))
            throw new InvalidDataException($"Unsupported WAV encoding: {format}.");
        if (format == 3 && bitsPerSample is not (32 or 64))
            throw new InvalidDataException($"Unsupported floating-point depth: {bitsPerSample} bits.");
        if (format == 1 && bitsPerSample is not (8 or 16 or 24 or 32))
            throw new InvalidDataException($"Unsupported PCM depth: {bitsPerSample} bits.");

        var frameCount = audioData.Length / blockAlign;
        var samples = new double[frameCount];
        var bytesPerSample = bitsPerSample / 8;
        for (var frame = 0; frame < frameCount; frame++)
        {
            var frameOffset = frame * blockAlign;
            var mono = 0d;
            for (var channel = 0; channel < channels; channel++)
            {
                var offset = frameOffset + channel * bytesPerSample;
                mono += DecodeSample(audioData.AsSpan(offset, bytesPerSample), format, bitsPerSample);
            }

            samples[frame] = mono / channels;
        }

        return samples;
    }

    private static double DecodeSample(ReadOnlySpan<byte> bytes, ushort format, ushort bitsPerSample)
    {
        if (format == 3)
        {
            return bitsPerSample == 32
                ? BinaryPrimitives.ReadSingleLittleEndian(bytes)
                : BinaryPrimitives.ReadDoubleLittleEndian(bytes);
        }

        return bitsPerSample switch
        {
            8 => (bytes[0] - 128) / 128d,
            16 => BinaryPrimitives.ReadInt16LittleEndian(bytes) / 32768d,
            24 => ReadInt24(bytes) / 8388608d,
            32 => BinaryPrimitives.ReadInt32LittleEndian(bytes) / 2147483648d,
            _ => throw new InvalidDataException("Unsupported PCM sample depth.")
        };
    }

    private static int ReadInt24(ReadOnlySpan<byte> bytes)
    {
        var value = bytes[0] | (bytes[1] << 8) | (bytes[2] << 16);
        return (value & 0x800000) == 0 ? value : value | unchecked((int)0xff000000);
    }

    private static string ReadFourCc(BinaryReader reader)
    {
        var bytes = reader.ReadBytes(4);
        if (bytes.Length != 4)
            throw new InvalidDataException("Unexpected end of WAV file.");
        return System.Text.Encoding.ASCII.GetString(bytes);
    }
}