using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Horse.Core
{
    /// <summary>
    /// Минимальный JSON без внешних зависимостей (System.Text.Json нет в netstandard2.1 у Unity,
    /// JsonUtility — это UnityEngine). Хватает для профиля и сводки забега.
    /// </summary>
    internal sealed class JsonWriter
    {
        private readonly StringBuilder _sb = new StringBuilder(1024);
        private readonly Stack<bool> _first = new Stack<bool>();
        private readonly bool _pretty;
        private bool _afterName;

        public JsonWriter(bool pretty) { _pretty = pretty; }

        public override string ToString() => _sb.ToString();

        public JsonWriter BeginObject() { Prefix(); _sb.Append('{'); _first.Push(true); return this; }
        public JsonWriter EndObject() { Close('}'); return this; }
        public JsonWriter BeginArray() { Prefix(); _sb.Append('['); _first.Push(true); return this; }
        public JsonWriter EndArray() { Close(']'); return this; }

        public JsonWriter Name(string name)
        {
            Prefix();
            WriteString(name);
            _sb.Append(_pretty ? ": " : ":");
            _afterName = true;
            return this;
        }

        public JsonWriter Value(long v) { Prefix(); _sb.Append(v.ToString(CultureInfo.InvariantCulture)); return this; }
        public JsonWriter Value(bool v) { Prefix(); _sb.Append(v ? "true" : "false"); return this; }
        public JsonWriter Value(string v) { Prefix(); if (v == null) _sb.Append("null"); else WriteString(v); return this; }

        public JsonWriter Field(string name, long v) => Name(name).Value(v);
        public JsonWriter Field(string name, bool v) => Name(name).Value(v);
        public JsonWriter Field(string name, string v) => Name(name).Value(v);

        /// <summary>Массив чисел в одну строку (компактно даже в pretty-режиме).</summary>
        public JsonWriter Field(string name, IReadOnlyList<int> values)
        {
            Name(name);
            Prefix();
            AppendInline(values.Count, i => values[i]);
            return this;
        }

        public JsonWriter Field(string name, IReadOnlyList<long> values)
        {
            Name(name);
            Prefix();
            AppendInline(values.Count, i => values[i]);
            return this;
        }

        private void AppendInline(int count, Func<int, long> get)
        {
            _sb.Append('[');
            for (int i = 0; i < count; i++)
            {
                if (i > 0) _sb.Append(',');
                _sb.Append(get(i).ToString(CultureInfo.InvariantCulture));
            }
            _sb.Append(']');
        }

        private void Prefix()
        {
            if (_afterName) { _afterName = false; return; }
            if (_first.Count == 0) return;
            bool first = _first.Pop();
            if (!first) _sb.Append(',');
            _first.Push(false);
            NewLine(_first.Count);
        }

        private void Close(char c)
        {
            bool empty = _first.Pop();
            if (!empty) NewLine(_first.Count);
            _sb.Append(c);
        }

        private void NewLine(int depth)
        {
            if (!_pretty) return;
            _sb.Append('\n');
            _sb.Append(' ', depth * 2);
        }

        private void WriteString(string s)
        {
            _sb.Append('"');
            foreach (char ch in s)
            {
                switch (ch)
                {
                    case '"': _sb.Append("\\\""); break;
                    case '\\': _sb.Append("\\\\"); break;
                    case '\n': _sb.Append("\\n"); break;
                    case '\r': _sb.Append("\\r"); break;
                    case '\t': _sb.Append("\\t"); break;
                    case '\b': _sb.Append("\\b"); break;
                    case '\f': _sb.Append("\\f"); break;
                    default:
                        if (ch < 0x20) _sb.Append("\\u").Append(((int)ch).ToString("x4", CultureInfo.InvariantCulture));
                        else _sb.Append(ch);
                        break;
                }
            }
            _sb.Append('"');
        }
    }

    /// <summary>
    /// Разбор JSON в дерево: объект → Dictionary&lt;string, object&gt;, массив → List&lt;object&gt;,
    /// целое → long, дробное → double, строка, bool, null.
    /// </summary>
    internal static class JsonReader
    {
        public static object Parse(string json)
        {
            if (json == null) throw new ArgumentNullException(nameof(json));
            int i = 0;
            object v = ParseValue(json, ref i, 0);
            SkipWs(json, ref i);
            if (i != json.Length) throw Error(json, i, "лишние символы после JSON");
            return v;
        }

        private const int MaxDepth = 64;

        private static object ParseValue(string s, ref int i, int depth)
        {
            if (depth > MaxDepth) throw Error(s, i, "слишком глубокая вложенность");
            SkipWs(s, ref i);
            if (i >= s.Length) throw Error(s, i, "неожиданный конец");
            char c = s[i];
            switch (c)
            {
                case '{': return ParseObject(s, ref i, depth);
                case '[': return ParseArray(s, ref i, depth);
                case '"': return ParseString(s, ref i);
                case 't': Expect(s, ref i, "true"); return true;
                case 'f': Expect(s, ref i, "false"); return false;
                case 'n': Expect(s, ref i, "null"); return null;
                default:
                    if (c == '-' || (c >= '0' && c <= '9')) return ParseNumber(s, ref i);
                    throw Error(s, i, "неожиданный символ '" + c + "'");
            }
        }

        private static Dictionary<string, object> ParseObject(string s, ref int i, int depth)
        {
            var obj = new Dictionary<string, object>(StringComparer.Ordinal);
            i++; // {
            SkipWs(s, ref i);
            if (i < s.Length && s[i] == '}') { i++; return obj; }
            while (true)
            {
                SkipWs(s, ref i);
                if (i >= s.Length || s[i] != '"') throw Error(s, i, "ожидалось имя поля");
                string key = ParseString(s, ref i);
                SkipWs(s, ref i);
                if (i >= s.Length || s[i] != ':') throw Error(s, i, "ожидалось ':'");
                i++;
                obj[key] = ParseValue(s, ref i, depth + 1);
                SkipWs(s, ref i);
                if (i >= s.Length) throw Error(s, i, "незакрытый объект");
                if (s[i] == ',') { i++; continue; }
                if (s[i] == '}') { i++; return obj; }
                throw Error(s, i, "ожидалось ',' или '}'");
            }
        }

        private static List<object> ParseArray(string s, ref int i, int depth)
        {
            var list = new List<object>();
            i++; // [
            SkipWs(s, ref i);
            if (i < s.Length && s[i] == ']') { i++; return list; }
            while (true)
            {
                list.Add(ParseValue(s, ref i, depth + 1));
                SkipWs(s, ref i);
                if (i >= s.Length) throw Error(s, i, "незакрытый массив");
                if (s[i] == ',') { i++; continue; }
                if (s[i] == ']') { i++; return list; }
                throw Error(s, i, "ожидалось ',' или ']'");
            }
        }

        private static string ParseString(string s, ref int i)
        {
            i++; // "
            var sb = new StringBuilder();
            while (i < s.Length)
            {
                char c = s[i++];
                if (c == '"') return sb.ToString();
                if (c != '\\') { sb.Append(c); continue; }
                if (i >= s.Length) break;
                char e = s[i++];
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
                        if (i + 4 > s.Length) throw Error(s, i, "обрезанный \\u");
                        sb.Append((char)int.Parse(s.Substring(i, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                        i += 4;
                        break;
                    default: throw Error(s, i, "неизвестный escape");
                }
            }
            throw Error(s, i, "незакрытая строка");
        }

        private static object ParseNumber(string s, ref int i)
        {
            int start = i;
            bool isFloat = false;
            if (s[i] == '-') i++;
            while (i < s.Length)
            {
                char c = s[i];
                if (c >= '0' && c <= '9') { i++; continue; }
                if (c == '.' || c == 'e' || c == 'E' || c == '+' || c == '-') { isFloat = true; i++; continue; }
                break;
            }
            string token = s.Substring(start, i - start);
            if (!isFloat && long.TryParse(token, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out long l)) return l;
            if (double.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out double d)) return d;
            throw Error(s, start, "плохое число");
        }

        private static void Expect(string s, ref int i, string word)
        {
            if (string.CompareOrdinal(s, i, word, 0, word.Length) != 0) throw Error(s, i, "ожидалось " + word);
            i += word.Length;
        }

        private static void SkipWs(string s, ref int i)
        {
            while (i < s.Length && (s[i] == ' ' || s[i] == '\t' || s[i] == '\n' || s[i] == '\r')) i++;
        }

        private static FormatException Error(string s, int i, string msg)
        {
            return new FormatException("JSON: " + msg + " (позиция " + i + ")");
        }

        // ---- Помощники чтения с значениями по умолчанию ----

        public static Dictionary<string, object> Obj(Dictionary<string, object> o, string key)
        {
            return o != null && o.TryGetValue(key, out object v) ? v as Dictionary<string, object> : null;
        }

        public static long Long(Dictionary<string, object> o, string key, long fallback = 0)
        {
            if (o == null || !o.TryGetValue(key, out object v) || v == null) return fallback;
            if (v is long l) return l;
            if (v is double d) return (long)d;
            return fallback;
        }

        public static int Int(Dictionary<string, object> o, string key, int fallback = 0)
        {
            long v = Long(o, key, fallback);
            return v > int.MaxValue ? int.MaxValue : (v < int.MinValue ? int.MinValue : (int)v);
        }

        /// <summary>Целое, если ключ есть и это число; иначе null (отличает «нет поля» от 0).</summary>
        public static int? OptInt(Dictionary<string, object> o, string key)
        {
            if (o == null || !o.TryGetValue(key, out object v) || !(v is long || v is double)) return null;
            return Int(o, key);
        }

        public static bool Bool(Dictionary<string, object> o, string key, bool fallback = false)
        {
            return o != null && o.TryGetValue(key, out object v) && v is bool b ? b : fallback;
        }

        public static List<object> Arr(Dictionary<string, object> o, string key)
        {
            return o != null && o.TryGetValue(key, out object v) ? v as List<object> : null;
        }

        public static string Str(Dictionary<string, object> o, string key, string fallback = "")
        {
            return o != null && o.TryGetValue(key, out object v) && v is string str ? str : fallback;
        }

        public static int[] IntArray(Dictionary<string, object> o, string key)
        {
            if (o == null || !o.TryGetValue(key, out object v) || !(v is List<object> list)) return null;
            var arr = new int[list.Count];
            for (int k = 0; k < list.Count; k++)
            {
                object e = list[k];
                long x = e is long l ? l : (e is double d ? (long)d : 0);
                arr[k] = x > int.MaxValue ? int.MaxValue : (x < 0 ? 0 : (int)x);
            }
            return arr;
        }

        public static long[] LongArray(Dictionary<string, object> o, string key)
        {
            if (o == null || !o.TryGetValue(key, out object v) || !(v is List<object> list)) return null;
            var arr = new long[list.Count];
            for (int k = 0; k < list.Count; k++)
            {
                object e = list[k];
                arr[k] = e is long l ? l : (e is double d ? (long)d : 0);
            }
            return arr;
        }
    }
}
