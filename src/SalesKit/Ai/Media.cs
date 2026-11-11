using System.Collections.Concurrent;
using Windows.Graphics.Imaging;

namespace SalesKit.Ai;

/// <summary>RIFF/WAVE reading (any PCM or float layout, down-mixed to mono 16-bit), writing, resampling and Whisper-sized chunk planning.</summary>
internal static class Wav
{
    internal const int WhisperRate = 16000;

    internal static (int Rate, short[] Pcm) ReadMono(string path) => ReadMono(File.ReadAllBytes(path));

    internal static (int Rate, short[] Pcm) ReadMono(byte[] data)
    {
        if (data.Length < 12 || Encoding.ASCII.GetString(data, 0, 4) != "RIFF" || Encoding.ASCII.GetString(data, 8, 4) != "WAVE")
            throw new InvalidDataException("The audio is not a RIFF/WAVE file.");
        int format = 0, channels = 0, rate = 0, bits = 0, dataStart = -1, dataLength = 0;
        int pos = 12;
        while (pos + 8 <= data.Length)
        {
            string id = Encoding.ASCII.GetString(data, pos, 4);
            long size = BitConverter.ToUInt32(data, pos + 4);
            int body = pos + 8;
            if (size > data.Length - body) size = data.Length - body; // streamed WAVs can carry placeholder sizes
            if (id == "fmt " && size >= 16)
            {
                format = BitConverter.ToUInt16(data, body);
                channels = BitConverter.ToUInt16(data, body + 2);
                rate = BitConverter.ToInt32(data, body + 4);
                bits = BitConverter.ToUInt16(data, body + 14);
                if (format == 0xFFFE && size >= 26) format = BitConverter.ToUInt16(data, body + 24);
            }
            else if (id == "data")
            {
                dataStart = body;
                dataLength = (int)size;
            }
            pos = body + (int)size + (int)(size & 1);
        }
        if (dataStart < 0 || channels <= 0 || rate <= 0) throw new InvalidDataException("The WAV file has no audio data.");
        if (!(format == 1 && bits is 8 or 16 or 24 or 32) && !(format == 3 && bits is 32 or 64))
            throw new InvalidDataException($"Unsupported WAV encoding (format {format}, {bits}-bit).");
        int bytesPer = bits / 8, frameBytes = bytesPer * channels, frames = dataLength / frameBytes;
        var pcm = new short[frames];
        for (int f = 0; f < frames; f++)
        {
            double sum = 0;
            for (int c = 0; c < channels; c++) sum += Sample(data, dataStart + f * frameBytes + c * bytesPer, format, bits);
            pcm[f] = (short)Math.Clamp(Math.Round(sum / channels * 32767.0), -32768, 32767);
        }
        return (rate, pcm);
    }

    private static double Sample(byte[] d, int at, int format, int bits) => (format, bits) switch
    {
        (1, 8) => (d[at] - 128) / 128.0,
        (1, 16) => BitConverter.ToInt16(d, at) / 32768.0,
        (1, 24) => (d[at] | d[at + 1] << 8 | (sbyte)d[at + 2] << 16) / 8388608.0,
        (1, 32) => BitConverter.ToInt32(d, at) / 2147483648.0,
        (3, 32) => BitConverter.ToSingle(d, at),
        _ => BitConverter.ToDouble(d, at),
    };

    internal static byte[] ToBytes(int rate, ReadOnlySpan<short> pcm)
    {
        using var stream = new MemoryStream(44 + pcm.Length * 2);
        using (var w = new BinaryWriter(stream, Encoding.ASCII, leaveOpen: true))
        {
            w.Write("RIFF"u8); w.Write(36 + pcm.Length * 2); w.Write("WAVE"u8);
            w.Write("fmt "u8); w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(rate); w.Write(rate * 2); w.Write((short)2); w.Write((short)16);
            w.Write("data"u8); w.Write(pcm.Length * 2);
            w.Write(MemoryMarshal.AsBytes(pcm));
        }
        return stream.ToArray();
    }

    internal static void Write(string path, int rate, ReadOnlySpan<short> pcm) => File.WriteAllBytes(path, ToBytes(rate, pcm));

    /// <summary>Box-averaged downsampling (cheap anti-aliasing) or linear upsampling; good enough for speech recognition.</summary>
    internal static short[] Resample(short[] pcm, int from, int to)
    {
        if (from == to || pcm.Length == 0) return pcm;
        double ratio = (double)from / to;
        int length = (int)(pcm.Length / ratio);
        var output = new short[length];
        for (int i = 0; i < length; i++)
        {
            if (ratio > 1)
            {
                int a = (int)(i * ratio), b = Math.Min(pcm.Length, Math.Max(a + 1, (int)((i + 1) * ratio)));
                long sum = 0;
                for (int k = a; k < b; k++) sum += pcm[k];
                output[i] = (short)(sum / (b - a));
            }
            else
            {
                double x = i * ratio;
                int a = (int)x, b = Math.Min(a + 1, pcm.Length - 1);
                double t = x - a;
                output[i] = (short)Math.Round(pcm[a] * (1 - t) + pcm[b] * t);
            }
        }
        return output;
    }

    /// <summary>
    /// Splits audio at the latest quiet point between min and max seconds: Whisper decodes one 30-second window per call,
    /// and cutting inside a pause keeps words whole. Energy is averaged over 20 ms frames and smoothed over ~200 ms.
    /// </summary>
    internal static List<(int Start, int End)> PlanChunks(short[] pcm, int rate, double maxSeconds = 28, double minSeconds = 12, int windowMs = 20, int smoothFrames = 10)
    {
        int total = pcm.Length;
        var chunks = new List<(int, int)>();
        if (total == 0) return chunks;
        int maxLen = (int)(maxSeconds * rate);
        if (total <= maxLen) { chunks.Add((0, total)); return chunks; }
        int window = Math.Max(1, rate * windowMs / 1000);
        int frames = (total + window - 1) / window;
        var prefix = new double[frames + 1];
        for (int k = 0; k < frames; k++)
        {
            int a = k * window, b = Math.Min(total, a + window);
            long sum = 0;
            for (int i = a; i < b; i++) sum += Math.Abs((int)pcm[i]);
            prefix[k + 1] = prefix[k] + (double)sum / (b - a);
        }
        int half = smoothFrames / 2;
        double Smoothed(int k)
        {
            int lo = Math.Max(0, k - half), hi = Math.Min(frames, k + half + 1);
            return (prefix[hi] - prefix[lo]) / (hi - lo);
        }
        int start = 0;
        while (total - start > maxLen)
        {
            int lo = (start + (int)(minSeconds * rate)) / window;
            int hi = Math.Max(lo + 1, (start + maxLen) / window);
            double floor = double.MaxValue;
            for (int k = lo; k < hi; k++) floor = Math.Min(floor, Smoothed(k));
            double quiet = Math.Max(floor * 1.5, floor + 30.0);
            int best = lo;
            for (int k = lo; k < hi; k++) if (Smoothed(k) <= quiet) best = k;
            int cut = best * window;
            if (cut <= start) cut = start + maxLen;
            chunks.Add((start, cut));
            start = cut;
        }
        chunks.Add((start, total));
        return chunks;
    }
}

internal sealed record WordScore(int Errors, int ReferenceWords, double Accuracy);

/// <summary>Word accuracy against a known script: lower-case words with digits spelled out, so "40%" equals "forty percent".</summary>
internal static class Words
{
    private static readonly string[] Ones = "zero one two three four five six seven eight nine ten eleven twelve thirteen fourteen fifteen sixteen seventeen eighteen nineteen".Split(' ');
    private static readonly string[] Tens = ["", "", "twenty", "thirty", "forty", "fifty", "sixty", "seventy", "eighty", "ninety"];

    internal static List<string> NumberWords(long n)
    {
        if (n < 20) return [Ones[n]];
        if (n < 100) return n % 10 == 0 ? [Tens[n / 10]] : [Tens[n / 10], Ones[n % 10]];
        if (n < 1000) return [Ones[n / 100], "hundred", .. n % 100 == 0 ? [] : NumberWords(n % 100)];
        if (n < 1_000_000) return [.. NumberWords(n / 1000), "thousand", .. n % 1000 == 0 ? [] : NumberWords(n % 1000)];
        return [n.ToString(CultureInfo.InvariantCulture)];
    }

    /// <summary>Thousands separators are dropped first, so "9,812" is one number as it is when spoken, and "7.4" reads "7 point 4".</summary>
    internal static List<string> Normalize(string text)
    {
        string lowered = Regex.Replace((text ?? "").ToLowerInvariant(), @"(?<=\d),(?=\d{3}\b)", "");
        lowered = Regex.Replace(lowered, @"(?<=\d)\.(?=\d)", " point ").Replace("%", " percent ").Replace("&", " and ");
        var words = new List<string>();
        foreach (Match match in Regex.Matches(lowered, @"[a-z]+|\d+"))
        {
            string token = match.Value;
            if (char.IsDigit(token[0]) && token.Length <= 6) words.AddRange(NumberWords(long.Parse(token, CultureInfo.InvariantCulture)));
            else words.Add(token);
        }
        return words;
    }

    internal static WordScore Errors(string reference, string hypothesis)
    {
        var refWords = Normalize(reference);
        var hyp = Normalize(hypothesis);
        var previous = Enumerable.Range(0, hyp.Count + 1).ToArray();
        for (int i = 1; i <= refWords.Count; i++)
        {
            var current = new int[hyp.Count + 1];
            current[0] = i;
            for (int j = 1; j <= hyp.Count; j++)
                current[j] = Math.Min(Math.Min(previous[j] + 1, current[j - 1] + 1), previous[j - 1] + (refWords[i - 1] == hyp[j - 1] ? 0 : 1));
            previous = current;
        }
        int errors = previous[^1];
        double accuracy = refWords.Count == 0 ? 0 : Math.Max(0, 1 - errors / (double)refWords.Count);
        return new WordScore(errors, refWords.Count, accuracy);
    }
}

internal sealed record PreparedImage(string Key, byte[] Png, int Width, int Height);

/// <summary>Photos are scaled once (longest side at most 896 px, Fant) and re-used, so the vision model only sees shapes it has warmed up on.</summary>
internal static class Images
{
    internal const int MaxSide = 896;
    private static readonly ConcurrentDictionary<string, PreparedImage> Cache = new(StringComparer.OrdinalIgnoreCase);

    internal static async Task<PreparedImage> PrepareAsync(string path, int maxSide = MaxSide)
    {
        string key = $"{Path.GetFullPath(path)}|{maxSide}";
        if (Cache.TryGetValue(key, out var hit)) return hit;
        byte[] data = await File.ReadAllBytesAsync(path);
        var prepared = await PrepareAsync(data, key, maxSide);
        Cache[key] = prepared;
        return prepared;
    }

    internal static async Task<PreparedImage> PrepareAsync(byte[] data, string key, int maxSide = MaxSide)
    {
        using var input = new MemoryStream(data);
        var decoder = await BitmapDecoder.CreateAsync(input.AsRandomAccessStream());
        uint width = decoder.PixelWidth, height = decoder.PixelHeight;
        double scale = Math.Min(1.0, maxSide / (double)Math.Max(width, height));
        uint targetWidth = Math.Max(1u, (uint)Math.Round(width * scale));
        uint targetHeight = Math.Max(1u, (uint)Math.Round(height * scale));
        var transform = new BitmapTransform { ScaledWidth = targetWidth, ScaledHeight = targetHeight, InterpolationMode = BitmapInterpolationMode.Fant };
        var pixels = await decoder.GetPixelDataAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Ignore, transform,
            ExifOrientationMode.IgnoreExifOrientation, ColorManagementMode.ColorManageToSRgb);
        byte[] raw = pixels.DetachPixelData();
        using var output = new MemoryStream();
        var encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId, output.AsRandomAccessStream());
        encoder.SetPixelData(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Ignore, targetWidth, targetHeight, 96, 96, raw);
        await encoder.FlushAsync();
        return new PreparedImage(key, output.ToArray(), (int)targetWidth, (int)targetHeight);
    }

    /// <summary>A small valid PNG of one color, for self-checks and for warming up when no photo is installed.</summary>
    internal static byte[] SolidPng(int width, int height)
    {
        using var raw = new MemoryStream();
        for (int y = 0; y < height; y++)
        {
            raw.WriteByte(0);
            for (int x = 0; x < width; x++) { raw.WriteByte(32); raw.WriteByte(64); raw.WriteByte(96); }
        }
        byte[] scanlines = raw.ToArray();
        using var zlib = new MemoryStream();
        using (var z = new System.IO.Compression.ZLibStream(zlib, System.IO.Compression.CompressionLevel.Fastest, leaveOpen: true)) z.Write(scanlines);
        using var png = new MemoryStream();
        png.Write([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);
        var header = new byte[13];
        System.Buffers.Binary.BinaryPrimitives.WriteInt32BigEndian(header, width);
        System.Buffers.Binary.BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4), height);
        header[8] = 8; header[9] = 2;
        WriteChunk(png, "IHDR", header);
        WriteChunk(png, "IDAT", zlib.ToArray());
        WriteChunk(png, "IEND", []);
        return png.ToArray();

        static void WriteChunk(Stream stream, string kind, byte[] data)
        {
            Span<byte> length = stackalloc byte[4];
            System.Buffers.Binary.BinaryPrimitives.WriteInt32BigEndian(length, data.Length);
            stream.Write(length);
            byte[] typeAndData = [.. Encoding.ASCII.GetBytes(kind), .. data];
            stream.Write(typeAndData);
            Span<byte> crc = stackalloc byte[4];
            System.Buffers.Binary.BinaryPrimitives.WriteUInt32BigEndian(crc, Crc32(typeAndData));
            stream.Write(crc);
        }
    }

    private static uint[]? _crcTable;

    internal static uint Crc32(byte[] data)
    {
        var table = _crcTable ??= Enumerable.Range(0, 256).Select(n =>
        {
            uint c = (uint)n;
            for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
            return c;
        }).ToArray();
        uint crc = 0xFFFFFFFFu;
        foreach (byte b in data) crc = table[(crc ^ b) & 0xFF] ^ (crc >> 8);
        return crc ^ 0xFFFFFFFFu;
    }
}
