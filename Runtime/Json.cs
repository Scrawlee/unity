using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace Scrawlee
{
    /// <summary>
    /// The JSON the bridge exchanges with the page. Values come out as
    /// <c>null</c>, <c>bool</c>, <c>long</c> (whole numbers), <c>double</c>,
    /// <c>string</c>, <c>List&lt;object&gt;</c> or <c>Dictionary&lt;string, object&gt;</c>.
    /// </summary>
    public static class Json
    {
        // ------------------------------------------------------------ read

        /// <summary>A key of a parsed object, or <c>null</c>.</summary>
        public static object Field(object obj, string key) =>
            obj is Dictionary<string, object> d && d.TryGetValue(key, out var v) ? v : null;

        public static object Parse(string text)
        {
            var p = new Reader(text);
            p.Space();
            var v = p.Value(0);
            p.Space();
            if (!p.End) throw new FormatException("trailing characters in JSON");
            return v;
        }

        /// <summary>
        /// A parsed value as <typeparamref name="T"/>: numbers, <c>bool</c>,
        /// <c>string</c>, <c>object</c>, <c>Dictionary&lt;string, object&gt;</c>,
        /// <c>List&lt;object&gt;</c>, and any class <c>JsonUtility</c> reads
        /// (public fields, <c>[Serializable]</c>).
        /// </summary>
        public static T As<T>(object value)
        {
            var t = typeof(T);
            if (value == null) return default;
            if (value is T same) return same;
            if (t == typeof(int)) return (T)(object)Convert.ToInt32(value, CultureInfo.InvariantCulture);
            if (t == typeof(long)) return (T)(object)Convert.ToInt64(value, CultureInfo.InvariantCulture);
            if (t == typeof(float)) return (T)(object)Convert.ToSingle(value, CultureInfo.InvariantCulture);
            if (t == typeof(double)) return (T)(object)Convert.ToDouble(value, CultureInfo.InvariantCulture);
            if (t == typeof(bool)) return (T)(object)Convert.ToBoolean(value, CultureInfo.InvariantCulture);
            if (t == typeof(string)) return (T)(object)(value as string ?? Write(value));
            return JsonUtility.FromJson<T>(Write(value));
        }

        sealed class Reader
        {
            readonly string s;
            int i;

            public Reader(string text) { s = text ?? ""; }
            public bool End => i >= s.Length;

            public void Space()
            {
                while (i < s.Length && (s[i] == ' ' || s[i] == '\t' || s[i] == '\n' || s[i] == '\r')) i++;
            }

            FormatException Bad() => new FormatException($"bad JSON at {i}");

            public object Value(int depth)
            {
                if (depth > 64) throw Bad();
                if (End) throw Bad();
                switch (s[i])
                {
                    case '{':
                    {
                        i++;
                        var d = new Dictionary<string, object>();
                        Space();
                        if (!End && s[i] == '}') { i++; return d; }
                        while (true)
                        {
                            Space();
                            if (End || s[i] != '"') throw Bad();
                            var k = Str();
                            Space();
                            if (End || s[i] != ':') throw Bad();
                            i++;
                            Space();
                            d[k] = Value(depth + 1);
                            Space();
                            if (End) throw Bad();
                            if (s[i] == ',') { i++; continue; }
                            if (s[i] == '}') { i++; return d; }
                            throw Bad();
                        }
                    }
                    case '[':
                    {
                        i++;
                        var a = new List<object>();
                        Space();
                        if (!End && s[i] == ']') { i++; return a; }
                        while (true)
                        {
                            Space();
                            a.Add(Value(depth + 1));
                            Space();
                            if (End) throw Bad();
                            if (s[i] == ',') { i++; continue; }
                            if (s[i] == ']') { i++; return a; }
                            throw Bad();
                        }
                    }
                    case '"':
                        return Str();
                    case 't':
                        return Word("true", true);
                    case 'f':
                        return Word("false", false);
                    case 'n':
                        return Word("null", null);
                    default:
                        return Number();
                }
            }

            object Word(string w, object v)
            {
                if (string.CompareOrdinal(s, i, w, 0, w.Length) != 0) throw Bad();
                i += w.Length;
                return v;
            }

            object Number()
            {
                int start = i;
                bool whole = true;
                if (i < s.Length && s[i] == '-') i++;
                while (i < s.Length)
                {
                    char c = s[i];
                    if (c >= '0' && c <= '9') { i++; continue; }
                    if (c == '.' || c == 'e' || c == 'E' || c == '+' || c == '-') { whole = false; i++; continue; }
                    break;
                }
                var text = s.Substring(start, i - start);
                if (text.Length == 0 || text == "-") throw Bad();
                if (whole && long.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var l)) return l;
                if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var d)) return d;
                throw Bad();
            }

            string Str()
            {
                i++;
                var b = new StringBuilder();
                while (true)
                {
                    if (End) throw Bad();
                    char c = s[i++];
                    if (c == '"') return b.ToString();
                    if (c != '\\') { b.Append(c); continue; }
                    if (End) throw Bad();
                    char e = s[i++];
                    switch (e)
                    {
                        case '"': b.Append('"'); break;
                        case '\\': b.Append('\\'); break;
                        case '/': b.Append('/'); break;
                        case 'b': b.Append('\b'); break;
                        case 'f': b.Append('\f'); break;
                        case 'n': b.Append('\n'); break;
                        case 'r': b.Append('\r'); break;
                        case 't': b.Append('\t'); break;
                        case 'u':
                            if (i + 4 > s.Length) throw Bad();
                            b.Append((char)int.Parse(s.Substring(i, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                            i += 4;
                            break;
                        default: throw Bad();
                    }
                }
            }
        }

        // ------------------------------------------------------------ write

        /// <summary>
        /// JSON for a value: numbers, <c>bool</c>, <c>string</c>, dictionaries
        /// with string keys, lists and arrays, and any other object through
        /// <c>JsonUtility.ToJson</c>.
        /// </summary>
        public static string Write(object value)
        {
            var b = new StringBuilder();
            Write(b, value, 0);
            return b.ToString();
        }

        static void Write(StringBuilder b, object v, int depth)
        {
            if (depth > 64) throw new ArgumentException("value nested too deep for JSON");
            switch (v)
            {
                case null: b.Append("null"); return;
                case bool x: b.Append(x ? "true" : "false"); return;
                case string x: Quote(b, x); return;
                case char x: Quote(b, x.ToString()); return;
                case Enum x: Quote(b, x.ToString()); return;
                case int _:
                case long _:
                case short _:
                case byte _:
                case sbyte _:
                case uint _:
                case ulong _:
                case ushort _:
                    b.Append(Convert.ToString(v, CultureInfo.InvariantCulture)); return;
                case float x: Num(b, x); return;
                case double x: Num(b, x); return;
                case decimal x: b.Append(x.ToString(CultureInfo.InvariantCulture)); return;
                case IDictionary d:
                {
                    b.Append('{');
                    bool first = true;
                    foreach (DictionaryEntry e in d)
                    {
                        if (!first) b.Append(',');
                        first = false;
                        Quote(b, Convert.ToString(e.Key, CultureInfo.InvariantCulture));
                        b.Append(':');
                        Write(b, e.Value, depth + 1);
                    }
                    b.Append('}');
                    return;
                }
                case IEnumerable list:
                {
                    b.Append('[');
                    bool first = true;
                    foreach (var x in list)
                    {
                        if (!first) b.Append(',');
                        first = false;
                        Write(b, x, depth + 1);
                    }
                    b.Append(']');
                    return;
                }
                default:
                    b.Append(JsonUtility.ToJson(v));
                    return;
            }
        }

        static void Num(StringBuilder b, double x)
        {
            if (double.IsNaN(x) || double.IsInfinity(x)) throw new ArgumentException("JSON has no NaN or infinity");
            b.Append(x.ToString("R", CultureInfo.InvariantCulture));
        }

        static void Quote(StringBuilder b, string s)
        {
            b.Append('"');
            foreach (char c in s)
            {
                switch (c)
                {
                    case '"': b.Append("\\\""); break;
                    case '\\': b.Append("\\\\"); break;
                    case '\n': b.Append("\\n"); break;
                    case '\r': b.Append("\\r"); break;
                    case '\t': b.Append("\\t"); break;
                    default:
                        if (c < 0x20) b.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        else b.Append(c);
                        break;
                }
            }
            b.Append('"');
        }
    }
}
