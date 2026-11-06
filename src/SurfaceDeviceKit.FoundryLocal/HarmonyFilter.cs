using System.Text;

namespace SurfaceDeviceKit.FoundryLocal;

/// <summary>
/// gpt-oss writes in Harmony channels: "analysis" (its reasoning) and "final" (the answer). When the runtime streams that framing
/// as plain text instead of labelling the reasoning, this keeps only the final channel and counts what it hides. Text with no
/// Harmony markers passes through unchanged, so it is safe on any stream. Markers split across chunks are held until complete.
/// </summary>
public sealed class HarmonyFilter
{
    private static readonly string[] Markers =
        ["<|start|>", "<|channel|>", "<|message|>", "<|end|>", "<|return|>", "<|endoftext|>", "<|call|>", "<|constrain|>"];

    private enum Mode { Message, Channel, Header, Done }

    private readonly StringBuilder _buffer = new();
    private readonly StringBuilder _header = new();
    private Mode _mode = Mode.Message;
    private string _channel = "final";
    private bool _started;

    /// <summary>Characters of reasoning (non-final channels) hidden so far.</summary>
    public int HiddenChars { get; private set; }

    /// <summary>Takes the next streamed piece and returns the part that belongs to the answer. Call once more with
    /// <paramref name="final"/> set when the stream ends, to release anything held back.</summary>
    public string Feed(string text, bool final = false)
    {
        _buffer.Append(text);
        var visible = new StringBuilder();
        while (_buffer.Length > 0)
        {
            string buffer = _buffer.ToString();
            int start = buffer.IndexOf("<|", StringComparison.Ordinal);
            if (!_started)
            {
                // The stream may open with a bare channel name ("analysis<|message|>") when the prompt already holds "<|channel|>".
                // Hold the first few characters until that is ruled in or out.
                if (start < 0 && buffer.Length < 12 && !final) break;
                if (start >= 0 && !final && buffer.Length - start < "<|message|>".Length && "<|message|>".StartsWith(buffer[start..], StringComparison.Ordinal)) break;
                _started = true;
                if (start > 0 && buffer.AsSpan(start).StartsWith("<|message|>") && buffer[..start].Trim() is { Length: > 0 and < 12 } word
                    && word.All(char.IsAsciiLetterLower))
                {
                    _channel = word;
                    _buffer.Clear().Append(buffer[(start + "<|message|>".Length)..]);
                    continue;
                }
            }
            if (start < 0)
            {
                // A trailing "<" may be the start of a marker: hold it for the next piece.
                int keep = !final && buffer.EndsWith('<') ? 1 : 0;
                Consume(buffer[..^keep], visible);
                _buffer.Clear().Append(buffer[^keep..]);
                break;
            }
            if (start > 0)
            {
                Consume(buffer[..start], visible);
                buffer = buffer[start..];
            }
            string? marker = Markers.FirstOrDefault(m => buffer.StartsWith(m, StringComparison.Ordinal));
            if (marker is null)
            {
                int close = buffer.IndexOf("|>", 2, StringComparison.Ordinal);
                bool pending = close < 0 && buffer.Length < 16 && buffer.Skip(2).All(c => char.IsAsciiLetterLower(c) || c is '_' or '|');
                if (pending && !final)
                {
                    _buffer.Clear().Append(buffer);
                    break;
                }
                if (close > 2 && close < 16 && buffer[2..close].All(c => char.IsAsciiLetterLower(c) || c == '_'))
                {
                    // An unknown control marker: drop it rather than show it.
                    _buffer.Clear().Append(buffer[(close + 2)..]);
                    continue;
                }
                // A literal "<|" in the model's text stays in its channel.
                Consume("<|", visible);
                _buffer.Clear().Append(buffer[2..]);
                continue;
            }
            _buffer.Clear().Append(buffer[marker.Length..]);
            switch (marker)
            {
                case "<|channel|>":
                    _mode = Mode.Channel;
                    _header.Clear();
                    break;
                case "<|start|>":
                    _mode = Mode.Header;
                    _channel = "final";
                    break;
                case "<|message|>":
                    if (_mode == Mode.Channel)
                    {
                        string header = _header.ToString().Trim();
                        int space = header.IndexOf(' ');
                        _channel = (space > 0 ? header[..space] : header) is { Length: > 0 } name ? name : "final";
                    }
                    _mode = Mode.Message;
                    break;
                case "<|end|>":
                    _mode = Mode.Header;
                    break;
                case "<|constrain|>":
                    break;
                default:
                    _mode = Mode.Done;
                    break;
            }
        }
        return visible.ToString();
    }

    private void Consume(string chunk, StringBuilder visible)
    {
        if (chunk.Length == 0) return;
        switch (_mode)
        {
            case Mode.Channel:
                _header.Append(chunk);
                break;
            case Mode.Message when _channel == "final":
                visible.Append(chunk);
                break;
            case Mode.Message:
                HiddenChars += chunk.Length;
                break;
        }
    }
}
