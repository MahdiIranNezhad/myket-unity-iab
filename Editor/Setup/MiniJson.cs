using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace MyketPlugin.Editor
{
    /// <summary>
    /// Minimal JSON reader/writer used to edit Packages/manifest.json.
    /// Objects become Dictionary&lt;string, object&gt; (insertion order kept), arrays List&lt;object&gt;.
    /// </summary>
    internal static class MiniJson
    {
        public static object Parse(string json)
        {
            var parser = new Parser(json);
            var value = parser.ReadValue();
            parser.SkipWhitespace();
            if (!parser.AtEnd)
                throw new FormatException("Unexpected data after the JSON value.");
            return value;
        }

        public static string Serialize(object value)
        {
            var builder = new StringBuilder();
            Write(builder, value, 0);
            builder.Append('\n');
            return builder.ToString();
        }

        private static void Write(StringBuilder builder, object value, int indent)
        {
            if (value == null)
            {
                builder.Append("null");
            }
            else if (value is string)
            {
                WriteString(builder, (string)value);
            }
            else if (value is bool)
            {
                builder.Append((bool)value ? "true" : "false");
            }
            else if (value is IDictionary<string, object>)
            {
                var dictionary = (IDictionary<string, object>)value;
                if (dictionary.Count == 0)
                {
                    builder.Append("{}");
                    return;
                }

                builder.Append("{\n");
                var index = 0;
                foreach (var pair in dictionary)
                {
                    builder.Append(' ', (indent + 1) * 2);
                    WriteString(builder, pair.Key);
                    builder.Append(": ");
                    Write(builder, pair.Value, indent + 1);
                    builder.Append(++index < dictionary.Count ? ",\n" : "\n");
                }
                builder.Append(' ', indent * 2).Append('}');
            }
            else if (value is IList)
            {
                var list = (IList)value;
                if (list.Count == 0)
                {
                    builder.Append("[]");
                    return;
                }

                builder.Append("[\n");
                for (var i = 0; i < list.Count; i++)
                {
                    builder.Append(' ', (indent + 1) * 2);
                    Write(builder, list[i], indent + 1);
                    builder.Append(i + 1 < list.Count ? ",\n" : "\n");
                }
                builder.Append(' ', indent * 2).Append(']');
            }
            else if (value is double || value is float || value is long || value is int)
            {
                builder.Append(Convert.ToString(value, CultureInfo.InvariantCulture));
            }
            else
            {
                WriteString(builder, value.ToString());
            }
        }

        private static void WriteString(StringBuilder builder, string text)
        {
            builder.Append('"');
            foreach (var c in text)
            {
                switch (c)
                {
                    case '"': builder.Append("\\\""); break;
                    case '\\': builder.Append("\\\\"); break;
                    case '\b': builder.Append("\\b"); break;
                    case '\f': builder.Append("\\f"); break;
                    case '\n': builder.Append("\\n"); break;
                    case '\r': builder.Append("\\r"); break;
                    case '\t': builder.Append("\\t"); break;
                    default:
                        if (c < 0x20)
                            builder.Append("\\u").Append(((int)c).ToString("x4"));
                        else
                            builder.Append(c);
                        break;
                }
            }
            builder.Append('"');
        }

        private sealed class Parser
        {
            private readonly string json;
            private int position;

            public Parser(string json)
            {
                this.json = json ?? string.Empty;
            }

            public bool AtEnd
            {
                get { return position >= json.Length; }
            }

            public void SkipWhitespace()
            {
                while (!AtEnd && char.IsWhiteSpace(json[position]))
                    position++;
            }

            public object ReadValue()
            {
                SkipWhitespace();
                if (AtEnd)
                    throw new FormatException("Unexpected end of JSON.");

                var c = json[position];
                switch (c)
                {
                    case '{': return ReadObject();
                    case '[': return ReadArray();
                    case '"': return ReadString();
                    case 't': Expect("true"); return true;
                    case 'f': Expect("false"); return false;
                    case 'n': Expect("null"); return null;
                    default: return ReadNumber();
                }
            }

            private Dictionary<string, object> ReadObject()
            {
                var result = new Dictionary<string, object>();
                position++;
                SkipWhitespace();
                if (!AtEnd && json[position] == '}')
                {
                    position++;
                    return result;
                }

                while (true)
                {
                    SkipWhitespace();
                    var key = ReadString();
                    SkipWhitespace();
                    Consume(':');
                    result[key] = ReadValue();
                    SkipWhitespace();
                    if (Peek() == ',')
                    {
                        position++;
                        continue;
                    }

                    Consume('}');
                    return result;
                }
            }

            private List<object> ReadArray()
            {
                var result = new List<object>();
                position++;
                SkipWhitespace();
                if (!AtEnd && json[position] == ']')
                {
                    position++;
                    return result;
                }

                while (true)
                {
                    result.Add(ReadValue());
                    SkipWhitespace();
                    if (Peek() == ',')
                    {
                        position++;
                        continue;
                    }

                    Consume(']');
                    return result;
                }
            }

            private string ReadString()
            {
                Consume('"');
                var builder = new StringBuilder();
                while (true)
                {
                    if (AtEnd)
                        throw new FormatException("Unterminated JSON string.");

                    var c = json[position++];
                    if (c == '"')
                        return builder.ToString();

                    if (c != '\\')
                    {
                        builder.Append(c);
                        continue;
                    }

                    if (AtEnd)
                        throw new FormatException("Unterminated JSON escape.");

                    var escaped = json[position++];
                    switch (escaped)
                    {
                        case '"': builder.Append('"'); break;
                        case '\\': builder.Append('\\'); break;
                        case '/': builder.Append('/'); break;
                        case 'b': builder.Append('\b'); break;
                        case 'f': builder.Append('\f'); break;
                        case 'n': builder.Append('\n'); break;
                        case 'r': builder.Append('\r'); break;
                        case 't': builder.Append('\t'); break;
                        case 'u':
                            if (position + 4 > json.Length)
                                throw new FormatException("Invalid JSON unicode escape.");
                            builder.Append((char)int.Parse(json.Substring(position, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                            position += 4;
                            break;
                        default:
                            throw new FormatException("Invalid JSON escape.");
                    }
                }
            }

            private object ReadNumber()
            {
                var start = position;
                while (!AtEnd && "+-0123456789.eE".IndexOf(json[position]) >= 0)
                    position++;

                if (start == position)
                    throw new FormatException("Unexpected character '" + json[position] + "' in JSON.");

                var text = json.Substring(start, position - start);
                long integer;
                if (long.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out integer))
                    return integer;
                return double.Parse(text, NumberStyles.Float, CultureInfo.InvariantCulture);
            }

            private char Peek()
            {
                if (AtEnd)
                    throw new FormatException("Unexpected end of JSON.");
                return json[position];
            }

            private void Consume(char expected)
            {
                SkipWhitespace();
                if (Peek() != expected)
                    throw new FormatException("Expected '" + expected + "' in JSON.");
                position++;
            }

            private void Expect(string word)
            {
                if (string.CompareOrdinal(json, position, word, 0, word.Length) != 0)
                    throw new FormatException("Invalid JSON literal.");
                position += word.Length;
            }
        }
    }
}
