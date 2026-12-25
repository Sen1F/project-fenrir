using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Fenrir.Config
{
    /// <summary>
    /// Minimal strict JSON reader. JsonUtility silently drops Dictionary and nullable fields,
    /// which the config files depend on. Engine-free so it can be tested outside Unity.
    /// </summary>
    public static class JsonLite
    {
        // Bounds recursion so corrupt input throws instead of overflowing the stack.
        private const int MaxDepth = 128;

        /// <summary>
        /// Returns Dictionary&lt;string, object&gt;, List&lt;object&gt;, string, double, bool or null.
        /// Throws <see cref="FormatException"/> on malformed input.
        /// </summary>
        public static object Parse(string json)
        {
            if (json == null)
                throw new FormatException("Invalid JSON at position 0: input is null.");

            var reader = new Reader(json);
            object value = reader.ReadValue(0);

            reader.SkipWhitespace();
            if (!reader.AtEnd)
                throw reader.Error("unexpected characters after the root value");

            return value;
        }

        private sealed class Reader
        {
            private readonly string _text;
            private int _pos;

            public Reader(string text) => _text = text;

            public bool AtEnd => _pos >= _text.Length;

            public FormatException Error(string reason) => Error(reason, _pos);

            private static FormatException Error(string reason, int position) =>
                new FormatException($"Invalid JSON at position {position}: {reason}.");

            // JSON allows only these four; char.IsWhiteSpace would accept more.
            public void SkipWhitespace()
            {
                while (!AtEnd && (_text[_pos] == ' ' || _text[_pos] == '\t' ||
                                  _text[_pos] == '\n' || _text[_pos] == '\r'))
                    _pos++;
            }

            public object ReadValue(int depth)
            {
                SkipWhitespace();
                if (AtEnd) throw Error("unexpected end of input");

                char c = _text[_pos];
                switch (c)
                {
                    case '{': return ReadObject(depth + 1);
                    case '[': return ReadArray(depth + 1);
                    case '"': return ReadString();
                    case 't': ReadLiteral("true");  return true;
                    case 'f': ReadLiteral("false"); return false;
                    case 'n': ReadLiteral("null");  return null;
                    default:
                        if (c == '-' || IsDigit(c)) return ReadNumber();
                        throw Error($"unexpected character '{c}'");
                }
            }

            private Dictionary<string, object> ReadObject(int depth)
            {
                if (depth > MaxDepth) throw Error("nesting too deep");
                _pos++;

                var result = new Dictionary<string, object>();
                SkipWhitespace();
                if (TryConsume('}')) return result;

                while (true)
                {
                    SkipWhitespace();
                    if (AtEnd || _text[_pos] != '"') throw Error("expected a string key");
                    string key = ReadString();

                    SkipWhitespace();
                    if (!TryConsume(':')) throw Error("expected ':'");
                    result[key] = ReadValue(depth);

                    SkipWhitespace();
                    if (TryConsume('}')) return result;
                    if (!TryConsume(',')) throw Error("expected ',' or '}'");
                }
            }

            private List<object> ReadArray(int depth)
            {
                if (depth > MaxDepth) throw Error("nesting too deep");
                _pos++;

                var result = new List<object>();
                SkipWhitespace();
                if (TryConsume(']')) return result;

                while (true)
                {
                    result.Add(ReadValue(depth));

                    SkipWhitespace();
                    if (TryConsume(']')) return result;
                    if (!TryConsume(',')) throw Error("expected ',' or ']'");
                }
            }

            private string ReadString()
            {
                int start = _pos;
                _pos++;

                var builder = new StringBuilder();
                while (!AtEnd)
                {
                    char c = _text[_pos++];
                    if (c == '"') return builder.ToString();
                    if (c < ' ') throw Error("unescaped control character in string", _pos - 1);
                    builder.Append(c == '\\' ? ReadEscape() : c);
                }

                throw Error("unterminated string", start);
            }

            private char ReadEscape()
            {
                int start = _pos - 1;
                if (AtEnd) throw Error("unterminated escape", start);

                char c = _text[_pos++];
                switch (c)
                {
                    case '"':  return '"';
                    case '\\': return '\\';
                    case '/':  return '/';
                    case 'b':  return '\b';
                    case 'f':  return '\f';
                    case 'n':  return '\n';
                    case 'r':  return '\r';
                    case 't':  return '\t';
                    case 'u':  return ReadUnicodeEscape(start);
                    default:   throw Error($"invalid escape '\\{c}'", start);
                }
            }

            private char ReadUnicodeEscape(int start)
            {
                const int hexLength = 4;
                if (_pos + hexLength > _text.Length) throw Error("truncated \\u escape", start);

                string hex = _text.Substring(_pos, hexLength);
                foreach (char digit in hex)
                    if (!Uri.IsHexDigit(digit)) throw Error("invalid \\u escape", start);

                _pos += hexLength;
                return (char)int.Parse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            }

            private double ReadNumber()
            {
                int start = _pos;

                TryConsume('-');
                // A leading zero ends the integer part, so "01" is rejected by the caller.
                if (!TryConsume('0')) ReadDigits();
                if (TryConsume('.')) ReadDigits();
                if (TryConsume('e') || TryConsume('E'))
                {
                    if (!TryConsume('+')) TryConsume('-');
                    ReadDigits();
                }

                string token = _text.Substring(start, _pos - start);

                // Out-of-range input throws on some runtimes and yields infinity on others.
                if (!double.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out double number)
                    || double.IsInfinity(number))
                    throw Error("number out of range", start);

                return number;
            }

            private void ReadDigits()
            {
                if (AtEnd || !IsDigit(_text[_pos])) throw Error("expected a digit");
                while (!AtEnd && IsDigit(_text[_pos])) _pos++;
            }

            private void ReadLiteral(string literal)
            {
                if (string.CompareOrdinal(_text, _pos, literal, 0, literal.Length) != 0)
                    throw Error($"expected '{literal}'");
                _pos += literal.Length;
            }

            private bool TryConsume(char expected)
            {
                if (AtEnd || _text[_pos] != expected) return false;
                _pos++;
                return true;
            }

            // char.IsDigit also matches non-ASCII digits, which JSON does not allow.
            private static bool IsDigit(char c) => c >= '0' && c <= '9';
        }
    }
}
