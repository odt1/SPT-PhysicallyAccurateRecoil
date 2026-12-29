using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace PhysicallyAccurateRecoil.Core;

internal enum JsonKind
{
    Null,
    Bool,
    Number,
    String,
    Array,
    Object,
}

/// <summary>
/// Tiny, zero-dependency JSON/JSONC parser (supports // comments, /* */ comments, and trailing commas)
/// so Core stays 100% dependency-free across netstandard2.1, Unity Mono, and .NET 10 test runners.
/// </summary>
internal sealed class JsonValue
{
    public JsonKind Kind { get; }
    public bool BoolValue { get; }
    public double NumberValue { get; }
    public string? StringValue { get; }
    public List<JsonValue>? ArrayValue { get; }
    public Dictionary<string, JsonValue>? ObjectValue { get; }

    public static readonly JsonValue Null = new(JsonKind.Null);

    private JsonValue(JsonKind kind) => Kind = kind;
    private JsonValue(bool b) { Kind = JsonKind.Bool; BoolValue = b; }
    private JsonValue(double n) { Kind = JsonKind.Number; NumberValue = n; }
    private JsonValue(string s) { Kind = JsonKind.String; StringValue = s; }
    private JsonValue(List<JsonValue> arr) { Kind = JsonKind.Array; ArrayValue = arr; }
    private JsonValue(Dictionary<string, JsonValue> obj) { Kind = JsonKind.Object; ObjectValue = obj; }

    public bool TryGetProperty(string key, out JsonValue value)
    {
        if (Kind == JsonKind.Object && ObjectValue != null && ObjectValue.TryGetValue(key, out JsonValue? found))
        {
            value = found;
            return true;
        }
        value = Null;
        return false;
    }

    public string? GetString(string key)
    {
        return TryGetProperty(key, out JsonValue v) && v.Kind == JsonKind.String ? v.StringValue : null;
    }

    public double? GetDouble(string key)
    {
        return TryGetProperty(key, out JsonValue v) && v.Kind == JsonKind.Number && SafeMath.IsFinite(v.NumberValue)
            ? v.NumberValue
            : null;
    }

    public bool? GetBool(string key)
    {
        return TryGetProperty(key, out JsonValue v) && v.Kind == JsonKind.Bool ? v.BoolValue : null;
    }

    public static JsonValue Parse(string text)
    {
        if (text == null)
            throw new FormatException("JSON input is null.");

        var parser = new Parser(text);
        JsonValue root = parser.ParseValue();
        parser.SkipWhitespaceAndComments();
        if (!parser.IsAtEnd)
            throw parser.Error("Unexpected trailing characters after JSON root.");
        return root;
    }

    private struct Parser
    {
        private const int MaxDepth = 64;
        private readonly string _s;
        private int _i;
        private int _line;
        private int _col;
        private int _depth;

        public Parser(string s)
        {
            _s = s;
            _i = 0;
            _line = 1;
            _col = 1;
            _depth = 0;
            // Strip UTF-8 BOM if present
            if (_s.Length > 0 && _s[0] == '\uFEFF')
            {
                _i = 1;
                _col = 2;
            }
        }

        public bool IsAtEnd => _i >= _s.Length;

        private char Peek() => _i < _s.Length ? _s[_i] : '\0';

        private char Next()
        {
            char c = _s[_i++];
            if (c == '\n') { _line++; _col = 1; }
            else { _col++; }
            return c;
        }

        public FormatException Error(string msg) => new($"Line {_line}, col {_col}: {msg}");

        public void SkipWhitespaceAndComments()
        {
            while (_i < _s.Length)
            {
                char c = _s[_i];
                if (c == ' ' || c == '\t' || c == '\r' || c == '\n')
                {
                    Next();
                    continue;
                }
                if (c == '/' && _i + 1 < _s.Length)
                {
                    char n = _s[_i + 1];
                    if (n == '/')
                    {
                        Next(); Next();
                        while (_i < _s.Length && _s[_i] != '\n') Next();
                        continue;
                    }
                    if (n == '*')
                    {
                        Next(); Next();
                        bool closed = false;
                        while (_i + 1 < _s.Length)
                        {
                            if (_s[_i] == '*' && _s[_i + 1] == '/')
                            {
                                Next(); Next();
                                closed = true;
                                break;
                            }
                            Next();
                        }
                        if (!closed)
                            throw Error("Unterminated block comment.");
                        continue;
                    }
                }
                break;
            }
        }

        public JsonValue ParseValue()
        {
            SkipWhitespaceAndComments();
            if (IsAtEnd)
                throw Error("Unexpected end of input.");

            char c = Peek();
            return c switch
            {
                '{' => ParseObject(),
                '[' => ParseArray(),
                '"' => new JsonValue(ParseString()),
                't' => ParseLiteral("true", new JsonValue(true)),
                'f' => ParseLiteral("false", new JsonValue(false)),
                'n' => ParseLiteral("null", Null),
                _ when c == '-' || (c >= '0' && c <= '9') => ParseNumber(),
                _ => throw Error($"Unexpected character '{c}'."),
            };
        }

        private JsonValue ParseObject()
        {
            if (++_depth > MaxDepth)
                throw Error($"JSON nesting depth exceeds maximum ({MaxDepth}).");
            try
            {
                Next(); // '{'
                var dict = new Dictionary<string, JsonValue>(StringComparer.OrdinalIgnoreCase);
                SkipWhitespaceAndComments();
                if (Peek() == '}')
                {
                    Next();
                    return new JsonValue(dict);
                }

                while (true)
                {
                    SkipWhitespaceAndComments();
                    if (Peek() == '}')
                    {
                        // Allow trailing comma
                        Next();
                        return new JsonValue(dict);
                    }
                    if (Peek() != '"')
                        throw Error("Expected string property name.");
                    string key = ParseString();
                    SkipWhitespaceAndComments();
                    if (Peek() != ':')
                        throw Error($"Expected ':' after property '{key}'.");
                    Next();
                    JsonValue val = ParseValue();
                    dict[key] = val;

                    SkipWhitespaceAndComments();
                    char sep = Peek();
                    if (sep == ',')
                    {
                        Next();
                        continue;
                    }
                    if (sep == '}')
                    {
                        Next();
                        return new JsonValue(dict);
                    }
                    throw Error($"Expected ',' or '}}' after property '{key}'.");
                }
            }
            finally
            {
                _depth--;
            }
        }

        private JsonValue ParseArray()
        {
            if (++_depth > MaxDepth)
                throw Error($"JSON nesting depth exceeds maximum ({MaxDepth}).");
            try
            {
                Next(); // '['
                var list = new List<JsonValue>();
                SkipWhitespaceAndComments();
                if (Peek() == ']')
                {
                    Next();
                    return new JsonValue(list);
                }

                while (true)
                {
                    SkipWhitespaceAndComments();
                    if (Peek() == ']')
                    {
                        // Allow trailing comma
                        Next();
                        return new JsonValue(list);
                    }
                    list.Add(ParseValue());
                    SkipWhitespaceAndComments();
                    char sep = Peek();
                    if (sep == ',')
                    {
                        Next();
                        continue;
                    }
                    if (sep == ']')
                    {
                        Next();
                        return new JsonValue(list);
                    }
                    throw Error("Expected ',' or ']' in array.");
                }
            }
            finally
            {
                _depth--;
            }
        }

        private string ParseString()
        {
            Next(); // '"'
            var sb = new StringBuilder(32);
            while (!IsAtEnd)
            {
                char c = Next();
                if (c == '"')
                    return sb.ToString();
                if (c == '\\')
                {
                    if (IsAtEnd) throw Error("Unterminated escape sequence.");
                    char esc = Next();
                    switch (esc)
                    {
                        case '"': sb.Append('"'); break;
                        case '\\': sb.Append('\\'); break;
                        case '/': sb.Append('/'); break;
                        case 'b': sb.Append('\b'); break;
                        case 'f': sb.Append('\f'); break;
                        case 'n': sb.Append('\n'); break;
                        case 'r': sb.Append('\r'); break;
                        case 't': sb.Append('\t'); break;
                        case 'u':
                            if (_i + 4 > _s.Length) throw Error("Invalid \\u escape.");
                            string hex = _s.Substring(_i, 4);
                            for (int k = 0; k < 4; k++)
                            {
                                char hc = Next();
                                if (!IsHexDigit(hc))
                                    throw Error($"Invalid unicode escape '\\u{hex}'.");
                            }
                            ushort code = ushort.Parse(hex, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture);
                            sb.Append((char)code);
                            break;
                        default:
                            throw Error($"Invalid escape '\\{esc}'.");
                    }
                }
                else
                {
                    sb.Append(c);
                }
            }
            throw Error("Unterminated string literal.");
        }

        private static bool IsHexDigit(char c)
            => (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F');

        private JsonValue ParseNumber()
        {
            int start = _i;
            if (Peek() == '-') Next();
            if (IsAtEnd || !char.IsDigit(Peek()))
                throw Error("Expected digit in number.");
            while (!IsAtEnd && char.IsDigit(Peek())) Next();
            if (!IsAtEnd && Peek() == '.')
            {
                Next();
                if (IsAtEnd || !char.IsDigit(Peek()))
                    throw Error("Expected digit after decimal point.");
                while (!IsAtEnd && char.IsDigit(Peek())) Next();
            }
            if (!IsAtEnd && (Peek() == 'e' || Peek() == 'E'))
            {
                Next();
                if (!IsAtEnd && (Peek() == '+' || Peek() == '-')) Next();
                if (IsAtEnd || !char.IsDigit(Peek()))
                    throw Error("Expected digit in exponent.");
                while (!IsAtEnd && char.IsDigit(Peek())) Next();
            }
            string slice = _s.Substring(start, _i - start);
            if (!double.TryParse(slice, NumberStyles.Float, CultureInfo.InvariantCulture, out double num))
                throw Error($"Invalid number '{slice}'.");
            return new JsonValue(num);
        }

        private JsonValue ParseLiteral(string expected, JsonValue result)
        {
            for (int k = 0; k < expected.Length; k++)
            {
                if (IsAtEnd || Next() != expected[k])
                    throw Error($"Expected '{expected}'.");
            }
            return result;
        }
    }
}
