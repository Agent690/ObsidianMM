using System.Text;

namespace ObsidianMM.Games.Steam;

/// <summary>A node in Valve's text KeyValues format (used by libraryfolders.vdf and appmanifest_*.acf).</summary>
public sealed class KvNode
{
    private readonly List<(string Key, KvNode Node)> _children = [];

    public string? Value { get; private init; }

    public IReadOnlyList<(string Key, KvNode Node)> Children => _children;

    public static KvNode Leaf(string value) => new() { Value = value };

    internal void Add(string key, KvNode node) => _children.Add((key, node));

    /// <summary>First child with this key (case-insensitive, as Steam treats keys).</summary>
    public KvNode? this[string key] =>
        _children.FirstOrDefault(c => string.Equals(c.Key, key, StringComparison.OrdinalIgnoreCase)).Node;

    public string? GetString(string key) => this[key]?.Value;
}

public sealed class KeyValuesFormatException(string message) : FormatException(message);

/// <summary>
/// Minimal, bounded KeyValues text parser. Launcher files are untrusted input: size, depth and node count are capped,
/// and malformed content raises <see cref="KeyValuesFormatException"/> instead of looping or overflowing the stack.
/// </summary>
public static class KeyValuesParser
{
    public const int MaxBytes = 1024 * 1024;
    public const int MaxDepth = 16;
    public const int MaxNodes = 50_000;
    public const int MaxTokenChars = 4096;

    public static KvNode ParseFile(string path)
    {
        var info = new FileInfo(path);
        if (!info.Exists)
        {
            throw new FileNotFoundException("KeyValues file not found.", path);
        }

        if (info.Length > MaxBytes)
        {
            throw new KeyValuesFormatException($"{info.Name} is larger than {MaxBytes / 1024} KiB.");
        }

        return Parse(File.ReadAllText(path, Encoding.UTF8));
    }

    public static KvNode Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (text.Length > MaxBytes)
        {
            throw new KeyValuesFormatException("KeyValues text is too large.");
        }

        var reader = new Reader(text);
        var root = new KvNode();
        var nodes = 0;
        ParseChildren(reader, root, depth: 0, ref nodes, expectClose: false);
        return root;
    }

    private static void ParseChildren(Reader reader, KvNode parent, int depth, ref int nodes, bool expectClose)
    {
        while (true)
        {
            var token = reader.Next();
            if (token is null)
            {
                if (expectClose)
                {
                    throw new KeyValuesFormatException("Unexpected end of file: missing '}'.");
                }

                return;
            }

            if (token.Value.Kind == TokenKind.Close)
            {
                if (!expectClose)
                {
                    throw new KeyValuesFormatException("Unexpected '}'.");
                }

                return;
            }

            if (token.Value.Kind != TokenKind.String)
            {
                throw new KeyValuesFormatException("Expected a key.");
            }

            if (++nodes > MaxNodes)
            {
                throw new KeyValuesFormatException("Too many entries.");
            }

            var key = token.Value.Text;
            var next = reader.Next() ?? throw new KeyValuesFormatException($"Missing value for '{key}'.");

            if (next.Kind == TokenKind.String)
            {
                parent.Add(key, KvNode.Leaf(next.Text));
            }
            else if (next.Kind == TokenKind.Open)
            {
                if (depth + 1 > MaxDepth)
                {
                    throw new KeyValuesFormatException("Nesting is too deep.");
                }

                var child = new KvNode();
                ParseChildren(reader, child, depth + 1, ref nodes, expectClose: true);
                parent.Add(key, child);
            }
            else
            {
                throw new KeyValuesFormatException($"Unexpected '}}' after '{key}'.");
            }
        }
    }

    private enum TokenKind
    {
        String,
        Open,
        Close,
    }

    private readonly record struct Token(TokenKind Kind, string Text);

    private sealed class Reader(string text)
    {
        private int _pos;

        public Token? Next()
        {
            SkipTrivia();
            if (_pos >= text.Length)
            {
                return null;
            }

            var c = text[_pos];
            switch (c)
            {
                case '{':
                    _pos++;
                    return new Token(TokenKind.Open, "{");
                case '}':
                    _pos++;
                    return new Token(TokenKind.Close, "}");
                case '"':
                    return new Token(TokenKind.String, ReadQuoted());
                default:
                    return new Token(TokenKind.String, ReadBare());
            }
        }

        private void SkipTrivia()
        {
            while (_pos < text.Length)
            {
                var c = text[_pos];
                if (char.IsWhiteSpace(c) || c == '﻿')
                {
                    _pos++;
                }
                else if (c == '/' && _pos + 1 < text.Length && text[_pos + 1] == '/')
                {
                    while (_pos < text.Length && text[_pos] != '\n')
                    {
                        _pos++;
                    }
                }
                else
                {
                    return;
                }
            }
        }

        private string ReadQuoted()
        {
            _pos++; // opening quote
            var sb = new StringBuilder();
            while (_pos < text.Length)
            {
                var c = text[_pos++];
                if (c == '"')
                {
                    return sb.ToString();
                }

                if (c == '\\' && _pos < text.Length)
                {
                    var e = text[_pos++];
                    sb.Append(e switch
                    {
                        'n' => '\n',
                        't' => '\t',
                        '\\' => '\\',
                        '"' => '"',
                        _ => e,
                    });
                }
                else
                {
                    sb.Append(c);
                }

                if (sb.Length > MaxTokenChars)
                {
                    throw new KeyValuesFormatException("A value is too long.");
                }
            }

            throw new KeyValuesFormatException("Unterminated string.");
        }

        private string ReadBare()
        {
            var start = _pos;
            while (_pos < text.Length && !char.IsWhiteSpace(text[_pos]) && text[_pos] is not ('{' or '}' or '"'))
            {
                _pos++;
                if (_pos - start > MaxTokenChars)
                {
                    throw new KeyValuesFormatException("A value is too long.");
                }
            }

            return text[start.._pos];
        }
    }
}
