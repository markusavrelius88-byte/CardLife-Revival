using System.Globalization;
using System.Text;

namespace CardLife.Core.Json;

/// <summary>
/// Разбор JSON с той же снисходительностью, что у разборщика игры (MiniJSON в Game.DataLoader):
/// запятые между элементами необязательны, лишние запятые допустимы. Такие ошибки есть в файлах игры,
/// например в GameData\GameSettings.json пропущена запятая после "VSensitivity" и стоит лишняя в конце.
/// Результат: Dictionary&lt;string, object?&gt; (порядок ключей сохраняется), List&lt;object?&gt;, string,
/// long, double, bool, null. Чистая реализация, код игры не копировался.
/// </summary>
public static class LenientJson
{
    public static object? Parse(string text)
    {
        var p = new Parser(text);
        p.SkipWs();
        var value = p.ReadValue();
        p.SkipWs();
        if (!p.End) throw p.Error("unexpected trailing characters");
        return value;
    }

    public static Dictionary<string, object?> ParseObject(string text) =>
        Parse(text) as Dictionary<string, object?> ?? throw new FormatException("JSON root is not an object");

    private sealed class Parser(string s)
    {
        private int _i;
        public bool End => _i >= s.Length;

        public FormatException Error(string message)
        {
            int line = 1, col = 1;
            for (int k = 0; k < _i && k < s.Length; k++) { if (s[k] == '\n') { line++; col = 1; } else col++; }
            return new FormatException($"JSON: {message} at line {line}, column {col}");
        }

        public void SkipWs()
        {
            while (_i < s.Length)
            {
                char c = s[_i];
                if (char.IsWhiteSpace(c) || c == '﻿') { _i++; continue; }
                if (c == '/' && _i + 1 < s.Length && s[_i + 1] == '/') { while (_i < s.Length && s[_i] != '\n') _i++; continue; }
                if (c == '/' && _i + 1 < s.Length && s[_i + 1] == '*')
                {
                    int end = s.IndexOf("*/", _i + 2, StringComparison.Ordinal);
                    _i = end < 0 ? s.Length : end + 2; continue;
                }
                break;
            }
        }

        private void SkipSeparators()
        {
            while (true) { SkipWs(); if (_i < s.Length && s[_i] == ',') _i++; else break; }
        }

        public object? ReadValue()
        {
            if (End) throw Error("unexpected end");
            char c = s[_i];
            switch (c)
            {
                case '{': return ReadObject();
                case '[': return ReadArray();
                case '"': return ReadString();
            }
            if (c == '-' || c == '+' || c == '.' || char.IsDigit(c)) return ReadNumber();
            if (Match("true")) return true;
            if (Match("false")) return false;
            if (Match("null")) return null;
            throw Error($"unexpected character '{c}'");
        }

        private bool Match(string word)
        {
            if (string.CompareOrdinal(s, _i, word, 0, word.Length) != 0) return false;
            _i += word.Length;
            return true;
        }

        private Dictionary<string, object?> ReadObject()
        {
            var obj = new Dictionary<string, object?>(StringComparer.Ordinal);
            _i++; // {
            while (true)
            {
                SkipSeparators();
                if (End) throw Error("unterminated object");
                if (s[_i] == '}') { _i++; return obj; }
                string key = s[_i] == '"' ? ReadString() : ReadBareKey();
                SkipWs();
                if (End || s[_i] != ':') throw Error($"':' expected after key \"{key}\"");
                _i++;
                SkipWs();
                obj[key] = ReadValue(); // повтор ключа: последнее значение, как у словаря в MiniJSON
            }
        }

        private string ReadBareKey()
        {
            int start = _i;
            while (_i < s.Length && (char.IsLetterOrDigit(s[_i]) || s[_i] == '_')) _i++;
            if (_i == start) throw Error("key expected");
            return s[start.._i];
        }

        private List<object?> ReadArray()
        {
            var list = new List<object?>();
            _i++; // [
            while (true)
            {
                SkipSeparators();
                if (End) throw Error("unterminated array");
                if (s[_i] == ']') { _i++; return list; }
                list.Add(ReadValue());
            }
        }

        private string ReadString()
        {
            var sb = new StringBuilder();
            _i++; // "
            while (true)
            {
                if (End) throw Error("unterminated string");
                char c = s[_i++];
                if (c == '"') return sb.ToString();
                if (c != '\\') { sb.Append(c); continue; }
                if (End) throw Error("bad escape");
                char e = s[_i++];
                switch (e)
                {
                    case 'n': sb.Append('\n'); break;
                    case 't': sb.Append('\t'); break;
                    case 'r': sb.Append('\r'); break;
                    case 'b': sb.Append('\b'); break;
                    case 'f': sb.Append('\f'); break;
                    case 'u':
                        if (_i + 4 > s.Length) throw Error("bad \\u escape");
                        sb.Append((char)Convert.ToInt32(s.Substring(_i, 4), 16));
                        _i += 4;
                        break;
                    default: sb.Append(e); break; // \" \\ \/ и прочее — как есть
                }
            }
        }

        private object ReadNumber()
        {
            int start = _i;
            while (_i < s.Length && "+-0123456789.eE".IndexOf(s[_i]) >= 0) _i++;
            string t = s[start.._i];
            if (t.IndexOfAny(['.', 'e', 'E']) < 0 && long.TryParse(t, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out long l))
                return l;
            if (double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out double d)) return d;
            _i = start;
            throw Error($"bad number '{t}'");
        }
    }
}
