using System.Buffers.Binary;
using System.Text;

namespace _3SK.ANALYSIS;

// Liest eine WAV-Datei als Mono-Signal mit Werten zwischen -1 und 1 ein. Mehrere Kanäle werden gemittelt.
// Unterstützt PCM mit 8, 16, 24 und 32 Bit sowie Float mit 32 und 64 Bit, auch im Extensible-Format.
// Aufbau des Formats: https://www.mmsp.ece.mcgill.ca/Documents/AudioFormats/WAVE/WAVE.html
public static class WavFileReader
{
    // Längere Dateien werden nach dieser Dauer abgeschnitten. Samples sind meist wenige Sekunden lang,
    // so bleibt die Analyse auch bei versehentlich gewählten langen Aufnahmen schnell.
    public static readonly TimeSpan MaxDuration = TimeSpan.FromSeconds(30);

    private const ushort PcmFormat = 1;
    private const ushort FloatFormat = 3;
    private const ushort ExtensibleFormat = 0xFFFE;

    public static (double[] Samples, uint SampleRate) Read(string path)
    {
        using var stream = File.OpenRead(path);
        using var reader = new BinaryReader(stream, Encoding.ASCII);

        if (new string(reader.ReadChars(4)) != "RIFF")
        {
            throw new InvalidDataException("Keine RIFF-Datei");
        }

        reader.ReadUInt32();
        if (new string(reader.ReadChars(4)) != "WAVE")
        {
            throw new InvalidDataException("Keine WAVE-Datei");
        }

        ushort format = 0, channels = 0, bitsPerSample = 0;
        uint sampleRate = 0;

        // Die Datei besteht aus Chunks (ID + Größe + Inhalt). Gebraucht werden "fmt " und "data".
        while (stream.Position + 8 <= stream.Length)
        {
            var chunkId = new string(reader.ReadChars(4));
            var chunkSize = reader.ReadUInt32();
            var chunkEnd = stream.Position + chunkSize;

            if (chunkId == "fmt ")
            {
                format = reader.ReadUInt16();
                channels = reader.ReadUInt16();
                sampleRate = reader.ReadUInt32();
                reader.ReadUInt32();
                reader.ReadUInt16();
                bitsPerSample = reader.ReadUInt16();

                // Beim Extensible-Format steht das eigentliche Format in den ersten zwei Bytes der SubFormat-GUID
                if (format == ExtensibleFormat && chunkSize >= 40)
                {
                    reader.ReadBytes(8);
                    format = reader.ReadUInt16();
                }
            }
            else if (chunkId == "data")
            {
                if (channels == 0 || sampleRate == 0 || bitsPerSample == 0)
                {
                    throw new InvalidDataException("data-Chunk vor dem fmt-Chunk");
                }

                // Nur so viele Bytes lesen, wie für MaxDuration gebraucht werden. Sonst würde eine versehentlich
                // gewählte lange Aufnahme komplett eingelesen und erst danach abgeschnitten.
                var maxBytes = (long)(MaxDuration.TotalSeconds * sampleRate) * channels * (bitsPerSample / 8);
                var available = Math.Min(Math.Min(chunkSize, stream.Length - stream.Position), maxBytes);
                return (ReadSamples(reader.ReadBytes((int)available), format, channels, bitsPerSample, sampleRate), sampleRate);
            }

            // Chunks sind auf gerade Byte-Anzahl aufgefüllt
            stream.Position = Math.Min(chunkEnd + (chunkSize & 1), stream.Length);
        }

        throw new InvalidDataException("Kein data-Chunk gefunden");
    }

    private static double[] ReadSamples(byte[] data, ushort format, ushort channels, ushort bitsPerSample, uint sampleRate)
    {
        var bytesPerSample = bitsPerSample / 8;
        var frameSize = bytesPerSample * channels;
        var frameCount = Math.Min(data.Length / frameSize, (long)(MaxDuration.TotalSeconds * sampleRate));

        var samples = new double[frameCount];
        for (var frame = 0; frame < frameCount; frame++)
        {
            var sum = 0.0;
            for (var channel = 0; channel < channels; channel++)
            {
                sum += ReadSample(data.AsSpan(frame * frameSize + channel * bytesPerSample, bytesPerSample), format, bitsPerSample);
            }
            samples[frame] = sum / channels;
        }

        return samples;
    }

    private static double ReadSample(ReadOnlySpan<byte> bytes, ushort format, ushort bitsPerSample) => (format, bitsPerSample) switch
    {
        (PcmFormat, 8)    => (bytes[0] - 128) / 128.0,
        (PcmFormat, 16)   => BinaryPrimitives.ReadInt16LittleEndian(bytes) / 32768.0,
        (PcmFormat, 24)   => ((bytes[2] << 24 | bytes[1] << 16 | bytes[0] << 8) >> 8) / 8388608.0,
        (PcmFormat, 32)   => BinaryPrimitives.ReadInt32LittleEndian(bytes) / 2147483648.0,
        (FloatFormat, 32) => BinaryPrimitives.ReadSingleLittleEndian(bytes),
        (FloatFormat, 64) => BinaryPrimitives.ReadDoubleLittleEndian(bytes),
        _ => throw new NotSupportedException($"WAV-Format {format} mit {bitsPerSample} Bit wird nicht unterstützt"),
    };
}
