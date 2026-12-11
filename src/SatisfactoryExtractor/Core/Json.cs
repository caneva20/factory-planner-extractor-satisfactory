using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace SatisfactoryExtractor.Core;

/// <summary>An object that keeps its members in insertion order, so written files stay stable.</summary>
internal sealed class JsonObject {
    private readonly List<KeyValuePair<string, object?>> _members = new();

    public IEnumerable<KeyValuePair<string, object?>> Members => _members;

    public object? this[string key] {
        get => _members.FirstOrDefault(member => member.Key == key).Value;
        set {
            var index = _members.FindIndex(member => member.Key == key);
            var entry = new KeyValuePair<string, object?>(key, value);

            if (index >= 0) {
                _members[index] = entry;
            }
            else {
                _members.Add(entry);
            }
        }
    }
}

/// <summary>
/// Minimal JSON reader and writer. Values are <see cref="JsonObject"/>, <see cref="List{T}"/> of object, string,
/// double, bool, or null. The game ships an old Newtonsoft.Json, so the extractor carries no JSON dependency.
/// </summary>
internal static class Json {
    public static object? Parse(string text) {
        var parser = new Parser(text);
        var value = parser.ReadValue();
        parser.RequireEnd();

        return value;
    }

    public static string Write(object? value) {
        var builder = new StringBuilder();
        WriteValue(builder, value, 0);
        builder.Append('\n');

        return builder.ToString();
    }

    public static byte[] ToBytes(object? value) => new UTF8Encoding(false).GetBytes(Write(value));

    private static void WriteValue(StringBuilder builder, object? value, int depth) {
        switch (value) {
            case null:
                builder.Append("null");
                break;
            case string text:
                WriteString(builder, text);
                break;
            case bool flag:
                builder.Append(flag ? "true" : "false");
                break;
            case int whole:
                builder.Append(whole.ToString(CultureInfo.InvariantCulture));
                break;
            case double number:
                builder.Append(FormatNumber(number));
                break;
            case JsonObject map:
                WriteObject(builder, map, depth);
                break;
            case IEnumerable<object?> list:
                WriteArray(builder, list.ToList(), depth);
                break;
            default:
                throw new InvalidDataException($"Cannot write a {value.GetType().Name} as JSON.");
        }
    }

    private static string FormatNumber(double number) {
        if (double.IsNaN(number) || double.IsInfinity(number)) {
            throw new InvalidDataException("JSON cannot hold a non-finite number.");
        }

        return Math.Abs(number) < 1e15 && number == Math.Floor(number)
            ? ((long) number).ToString(CultureInfo.InvariantCulture)
            : number.ToString("R", CultureInfo.InvariantCulture);
    }

    private static void WriteObject(StringBuilder builder, JsonObject map, int depth) {
        var members = map.Members.ToList();

        if (members.Count == 0) {
            builder.Append("{}");
            return;
        }

        builder.Append("{\n");

        for (var index = 0; index < members.Count; index++) {
            builder.Append(' ', (depth + 1) * 2);
            WriteString(builder, members[index].Key);
            builder.Append(": ");
            WriteValue(builder, members[index].Value, depth + 1);
            builder.Append(index < members.Count - 1 ? ",\n" : "\n");
        }

        builder.Append(' ', depth * 2).Append('}');
    }

    private static void WriteArray(StringBuilder builder, IReadOnlyList<object?> list, int depth) {
        if (list.Count == 0) {
            builder.Append("[]");
            return;
        }

        builder.Append("[\n");

        for (var index = 0; index < list.Count; index++) {
            builder.Append(' ', (depth + 1) * 2);
            WriteValue(builder, list[index], depth + 1);
            builder.Append(index < list.Count - 1 ? ",\n" : "\n");
        }

        builder.Append(' ', depth * 2).Append(']');
    }

    private static void WriteString(StringBuilder builder, string text) {
        builder.Append('"');

        foreach (var character in text) {
            switch (character) {
                case '"': builder.Append("\\\""); break;
                case '\\': builder.Append("\\\\"); break;
                case '\n': builder.Append("\\n"); break;
                case '\r': builder.Append("\\r"); break;
                case '\t': builder.Append("\\t"); break;
                default:
                    if (character < ' ') {
                        builder.Append("\\u").Append(((int) character).ToString("x4", CultureInfo.InvariantCulture));
                    }
                    else {
                        builder.Append(character);
                    }

                    break;
            }
        }

        builder.Append('"');
    }

    private sealed class Parser(string text) {
        private int _position;

        public object? ReadValue() {
            SkipWhitespace();

            if (_position >= text.Length) {
                throw Error("Unexpected end of JSON.");
            }

            switch (text[_position]) {
                case '{': return ReadObject();
                case '[': return ReadArray();
                case '"': return ReadString();
                case 't': ReadLiteral("true"); return true;
                case 'f': ReadLiteral("false"); return false;
                case 'n': ReadLiteral("null"); return null;
                default: return ReadNumber();
            }
        }

        public void RequireEnd() {
            SkipWhitespace();

            if (_position != text.Length) {
                throw Error("Unexpected content after the JSON value.");
            }
        }

        private JsonObject ReadObject() {
            var map = new JsonObject();
            _position++;
            SkipWhitespace();

            if (Consume('}')) {
                return map;
            }

            do {
                SkipWhitespace();
                var key = ReadString();
                SkipWhitespace();
                Expect(':');
                map[key] = ReadValue();
                SkipWhitespace();
            } while (Consume(','));

            Expect('}');

            return map;
        }

        private List<object?> ReadArray() {
            var list = new List<object?>();
            _position++;
            SkipWhitespace();

            if (Consume(']')) {
                return list;
            }

            do {
                list.Add(ReadValue());
                SkipWhitespace();
            } while (Consume(','));

            Expect(']');

            return list;
        }

        private string ReadString() {
            Expect('"');
            var builder = new StringBuilder();

            while (true) {
                if (_position >= text.Length) {
                    throw Error("Unterminated string.");
                }

                var character = text[_position++];

                if (character == '"') {
                    return builder.ToString();
                }

                if (character != '\\') {
                    builder.Append(character);
                    continue;
                }

                if (_position >= text.Length) {
                    throw Error("Unterminated escape.");
                }

                var escape = text[_position++];

                switch (escape) {
                    case '"': builder.Append('"'); break;
                    case '\\': builder.Append('\\'); break;
                    case '/': builder.Append('/'); break;
                    case 'b': builder.Append('\b'); break;
                    case 'f': builder.Append('\f'); break;
                    case 'n': builder.Append('\n'); break;
                    case 'r': builder.Append('\r'); break;
                    case 't': builder.Append('\t'); break;
                    case 'u':
                        if (_position + 4 > text.Length) {
                            throw Error("Invalid unicode escape.");
                        }

                        builder.Append((char) int.Parse(text.Substring(_position, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                        _position += 4;
                        break;
                    default:
                        throw Error($"Invalid escape '\\{escape}'.");
                }
            }
        }

        private double ReadNumber() {
            var start = _position;

            while (_position < text.Length && "+-0123456789.eE".IndexOf(text[_position]) >= 0) {
                _position++;
            }

            if (!double.TryParse(text.Substring(start, _position - start), NumberStyles.Float, CultureInfo.InvariantCulture, out var number)) {
                throw Error("Invalid number.");
            }

            return number;
        }

        private void ReadLiteral(string literal) {
            if (string.CompareOrdinal(text, _position, literal, 0, literal.Length) != 0) {
                throw Error($"Expected '{literal}'.");
            }

            _position += literal.Length;
        }

        private void SkipWhitespace() {
            while (_position < text.Length && char.IsWhiteSpace(text[_position])) {
                _position++;
            }
        }

        private bool Consume(char expected) {
            if (_position < text.Length && text[_position] == expected) {
                _position++;
                return true;
            }

            return false;
        }

        private void Expect(char expected) {
            if (!Consume(expected)) {
                throw Error($"Expected '{expected}'.");
            }
        }

        private InvalidDataException Error(string message) => new($"{message} (at character {_position})");
    }
}
