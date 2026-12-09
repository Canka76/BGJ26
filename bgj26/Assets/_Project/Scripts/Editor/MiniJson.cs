using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace BGJ26.Editor
{
    /// <summary>
    /// Minimal recursive-descent JSON reader. Editor-only (used by ArcweaveImporter to read
    /// Arcweave exports, whose elements/connections/boards/components are UUID-keyed objects
    /// that JsonUtility cannot deserialize). Performance is not a concern here.
    /// Produces: Dictionary&lt;string,object&gt; | List&lt;object&gt; | string | double | bool | null.
    /// </summary>
    public static class MiniJson
    {
        public static object Deserialize(string json)
        {
            if (json == null) throw new ArgumentNullException(nameof(json));

            int i = 0;
            SkipWhitespace(json, ref i);
            object value = ParseValue(json, ref i);
            SkipWhitespace(json, ref i);
            if (i != json.Length)
                throw new FormatException($"MiniJson: unexpected trailing content at offset {i}");
            return value;
        }

        private static object ParseValue(string s, ref int i)
        {
            SkipWhitespace(s, ref i);
            if (i >= s.Length)
                throw new FormatException($"MiniJson: unexpected end of input at offset {i}");

            char c = s[i];
            switch (c)
            {
                case '{': return ParseObject(s, ref i);
                case '[': return ParseArray(s, ref i);
                case '"': return ParseString(s, ref i);
                case 't':
                case 'f': return ParseBoolLiteral(s, ref i);
                case 'n': return ParseNullLiteral(s, ref i);
                default:
                    if (c == '-' || (c >= '0' && c <= '9')) return ParseNumber(s, ref i);
                    throw new FormatException($"MiniJson: unexpected character '{c}' at offset {i}");
            }
        }

        private static Dictionary<string, object> ParseObject(string s, ref int i)
        {
            var dict = new Dictionary<string, object>();
            i++; // consume '{'
            SkipWhitespace(s, ref i);
            if (i < s.Length && s[i] == '}') { i++; return dict; }

            while (true)
            {
                SkipWhitespace(s, ref i);
                if (i >= s.Length || s[i] != '"')
                    throw new FormatException($"MiniJson: expected string key at offset {i}");

                string key = ParseString(s, ref i);
                SkipWhitespace(s, ref i);
                if (i >= s.Length || s[i] != ':')
                    throw new FormatException($"MiniJson: expected ':' at offset {i}");
                i++; // consume ':'

                object val = ParseValue(s, ref i);
                dict[key] = val;

                SkipWhitespace(s, ref i);
                if (i >= s.Length)
                    throw new FormatException($"MiniJson: unexpected end of input at offset {i}");
                if (s[i] == ',') { i++; continue; }
                if (s[i] == '}') { i++; break; }
                throw new FormatException($"MiniJson: expected ',' or '}}' at offset {i}");
            }

            return dict;
        }

        private static List<object> ParseArray(string s, ref int i)
        {
            var list = new List<object>();
            i++; // consume '['
            SkipWhitespace(s, ref i);
            if (i < s.Length && s[i] == ']') { i++; return list; }

            while (true)
            {
                object val = ParseValue(s, ref i);
                list.Add(val);

                SkipWhitespace(s, ref i);
                if (i >= s.Length)
                    throw new FormatException($"MiniJson: unexpected end of input at offset {i}");
                if (s[i] == ',') { i++; continue; }
                if (s[i] == ']') { i++; break; }
                throw new FormatException($"MiniJson: expected ',' or ']' at offset {i}");
            }

            return list;
        }

        private static string ParseString(string s, ref int i)
        {
            var sb = new StringBuilder();
            i++; // consume opening quote

            while (true)
            {
                if (i >= s.Length)
                    throw new FormatException($"MiniJson: unterminated string at offset {i}");

                char c = s[i];
                if (c == '"') { i++; break; }

                if (c == '\\')
                {
                    i++;
                    if (i >= s.Length)
                        throw new FormatException($"MiniJson: unterminated escape at offset {i}");

                    char e = s[i];
                    switch (e)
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
                            if (i + 4 >= s.Length)
                                throw new FormatException($"MiniJson: incomplete unicode escape at offset {i}");
                            string hex = s.Substring(i + 1, 4);
                            if (!int.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int code))
                                throw new FormatException($"MiniJson: invalid unicode escape at offset {i}");
                            sb.Append((char)code);
                            i += 4;
                            break;
                        default:
                            throw new FormatException($"MiniJson: invalid escape '\\{e}' at offset {i}");
                    }
                    i++;
                }
                else
                {
                    sb.Append(c);
                    i++;
                }
            }

            return sb.ToString();
        }

        private static object ParseNumber(string s, ref int i)
        {
            int start = i;
            if (i < s.Length && s[i] == '-') i++;
            while (i < s.Length && s[i] >= '0' && s[i] <= '9') i++;
            if (i < s.Length && s[i] == '.')
            {
                i++;
                while (i < s.Length && s[i] >= '0' && s[i] <= '9') i++;
            }
            if (i < s.Length && (s[i] == 'e' || s[i] == 'E'))
            {
                i++;
                if (i < s.Length && (s[i] == '+' || s[i] == '-')) i++;
                while (i < s.Length && s[i] >= '0' && s[i] <= '9') i++;
            }

            string numStr = s.Substring(start, i - start);
            if (!double.TryParse(numStr, NumberStyles.Float, CultureInfo.InvariantCulture, out double result))
                throw new FormatException($"MiniJson: invalid number '{numStr}' at offset {start}");
            return result;
        }

        private static object ParseBoolLiteral(string s, ref int i)
        {
            if (i + 4 <= s.Length && string.CompareOrdinal(s, i, "true", 0, 4) == 0) { i += 4; return true; }
            if (i + 5 <= s.Length && string.CompareOrdinal(s, i, "false", 0, 5) == 0) { i += 5; return false; }
            throw new FormatException($"MiniJson: invalid literal at offset {i}");
        }

        private static object ParseNullLiteral(string s, ref int i)
        {
            if (i + 4 <= s.Length && string.CompareOrdinal(s, i, "null", 0, 4) == 0) { i += 4; return null; }
            throw new FormatException($"MiniJson: invalid literal at offset {i}");
        }

        private static void SkipWhitespace(string s, ref int i)
        {
            while (i < s.Length && (s[i] == ' ' || s[i] == '\t' || s[i] == '\n' || s[i] == '\r')) i++;
        }

        // --- null-safe helpers ---------------------------------------------------

        /// <summary>Null-safe cast; returns null when <paramref name="v"/> is not a JSON object.</summary>
        public static Dictionary<string, object> Obj(object v) => v as Dictionary<string, object>;

        /// <summary>Null-safe cast; returns null when <paramref name="v"/> is not a JSON array.</summary>
        public static List<object> Arr(object v) => v as List<object>;

        /// <summary>Null-safe cast; returns "" when <paramref name="v"/> is not a JSON string.</summary>
        public static string Str(object v) => v as string ?? string.Empty;

        /// <summary>Null-safe cast; returns 0 when <paramref name="v"/> is not a JSON number.</summary>
        public static double Num(object v) => v is double d ? d : 0.0;

        /// <summary>Null-safe cast; returns false when <paramref name="v"/> is not a JSON bool.</summary>
        public static bool Bool(object v) => v is bool b && b;
    }
}
