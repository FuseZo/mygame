// JsonUtility แบบย่อของ Unity: อ่านและเขียนเฉพาะ field public ของคลาส [Serializable]
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text;

namespace UnityEngine
{
    public static class JsonUtility
    {
        public static T FromJson<T>(string json)
        {
            object value = Parse(json);
            if (value == null) return default(T);
            return (T)Bind(typeof(T), value);
        }

        public static string ToJson(object value)
        {
            var text = new StringBuilder();
            Write(text, value);
            return text.ToString();
        }

        // ---------- อ่าน ----------

        static object Parse(string json)
        {
            int at = 0;
            object value = ReadValue(json, ref at);
            SkipSpace(json, ref at);
            return at >= json.Length ? value : throw new FormatException("Unexpected text at " + at);
        }

        static object ReadValue(string json, ref int at)
        {
            SkipSpace(json, ref at);
            if (at >= json.Length) throw new FormatException("Unexpected end of JSON");
            switch (json[at])
            {
                case '{': return ReadObject(json, ref at);
                case '[': return ReadArray(json, ref at);
                case '"': return ReadString(json, ref at);
                case 't': Expect(json, ref at, "true"); return true;
                case 'f': Expect(json, ref at, "false"); return false;
                case 'n': Expect(json, ref at, "null"); return null;
                default: return ReadNumber(json, ref at);
            }
        }

        static Dictionary<string, object> ReadObject(string json, ref int at)
        {
            var result = new Dictionary<string, object>();
            at++; // {
            SkipSpace(json, ref at);
            if (json[at] == '}') { at++; return result; }
            while (true)
            {
                SkipSpace(json, ref at);
                string key = ReadString(json, ref at);
                SkipSpace(json, ref at);
                if (json[at] != ':') throw new FormatException("Expected : at " + at);
                at++;
                result[key] = ReadValue(json, ref at);
                SkipSpace(json, ref at);
                if (json[at] == ',') { at++; continue; }
                if (json[at] == '}') { at++; return result; }
                throw new FormatException("Expected , or } at " + at);
            }
        }

        static List<object> ReadArray(string json, ref int at)
        {
            var result = new List<object>();
            at++; // [
            SkipSpace(json, ref at);
            if (json[at] == ']') { at++; return result; }
            while (true)
            {
                result.Add(ReadValue(json, ref at));
                SkipSpace(json, ref at);
                if (json[at] == ',') { at++; continue; }
                if (json[at] == ']') { at++; return result; }
                throw new FormatException("Expected , or ] at " + at);
            }
        }

        static string ReadString(string json, ref int at)
        {
            if (json[at] != '"') throw new FormatException("Expected string at " + at);
            at++;
            var text = new StringBuilder();
            while (json[at] != '"')
            {
                if (json[at] == '\\')
                {
                    at++;
                    switch (json[at])
                    {
                        case 'n': text.Append('\n'); break;
                        case 't': text.Append('\t'); break;
                        case 'r': text.Append('\r'); break;
                        case 'b': text.Append('\b'); break;
                        case 'f': text.Append('\f'); break;
                        case 'u':
                            text.Append((char)int.Parse(json.Substring(at + 1, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                            at += 4;
                            break;
                        default: text.Append(json[at]); break;
                    }
                    at++;
                }
                else
                {
                    text.Append(json[at]);
                    at++;
                }
            }

            at++;
            return text.ToString();
        }

        static double ReadNumber(string json, ref int at)
        {
            int start = at;
            while (at < json.Length && (char.IsDigit(json[at]) || "+-.eE".IndexOf(json[at]) >= 0)) at++;
            return double.Parse(json.Substring(start, at - start), CultureInfo.InvariantCulture);
        }

        static void Expect(string json, ref int at, string word)
        {
            if (string.CompareOrdinal(json, at, word, 0, word.Length) != 0) throw new FormatException("Expected " + word + " at " + at);
            at += word.Length;
        }

        static void SkipSpace(string json, ref int at)
        {
            while (at < json.Length && char.IsWhiteSpace(json[at])) at++;
        }

        // ---------- แปลงเป็นข้อมูล ----------

        static object Bind(Type type, object value)
        {
            if (value == null) return null;
            if (type == typeof(string)) return value as string ?? Convert.ToString(value, CultureInfo.InvariantCulture);
            if (type.IsEnum) return Enum.Parse(type, Convert.ToString(value, CultureInfo.InvariantCulture), true);
            if (type == typeof(bool)) return Convert.ToBoolean(value, CultureInfo.InvariantCulture);
            if (type == typeof(int)) return Convert.ToInt32(Convert.ToDouble(value, CultureInfo.InvariantCulture));
            if (type == typeof(long)) return Convert.ToInt64(Convert.ToDouble(value, CultureInfo.InvariantCulture));
            if (type == typeof(float)) return (float)Convert.ToDouble(value, CultureInfo.InvariantCulture);
            if (type == typeof(double)) return Convert.ToDouble(value, CultureInfo.InvariantCulture);
            if (type == typeof(byte)) return Convert.ToByte(Convert.ToDouble(value, CultureInfo.InvariantCulture));

            if (type.IsArray)
            {
                var items = value as List<object> ?? throw new FormatException("Expected an array for " + type.Name);
                Type element = type.GetElementType();
                Array array = Array.CreateInstance(element, items.Count);
                for (int i = 0; i < items.Count; i++) array.SetValue(Bind(element, items[i]), i);
                return array;
            }

            var fields = value as Dictionary<string, object> ?? throw new FormatException("Expected an object for " + type.Name);
            object made = Activator.CreateInstance(type);
            foreach (FieldInfo field in type.GetFields(BindingFlags.Public | BindingFlags.Instance))
                if (fields.TryGetValue(field.Name, out object fieldValue)) field.SetValue(made, Bind(field.FieldType, fieldValue));
            return made;
        }

        // ---------- เขียน ----------

        static void Write(StringBuilder text, object value)
        {
            switch (value)
            {
                case null: text.Append("null"); return;
                case string s: WriteString(text, s); return;
                case bool b: text.Append(b ? "true" : "false"); return;
                case float f: text.Append(f.ToString("R", CultureInfo.InvariantCulture)); return;
                case double d: text.Append(d.ToString("R", CultureInfo.InvariantCulture)); return;
                case int i: text.Append(i.ToString(CultureInfo.InvariantCulture)); return;
                case long l: text.Append(l.ToString(CultureInfo.InvariantCulture)); return;
                case byte b: text.Append(b.ToString(CultureInfo.InvariantCulture)); return;
            }

            if (value is IEnumerable list && !(value is string))
            {
                text.Append('[');
                bool first = true;
                foreach (object item in list)
                {
                    if (!first) text.Append(',');
                    first = false;
                    Write(text, item);
                }

                text.Append(']');
                return;
            }

            if (value.GetType().IsEnum)
            {
                WriteString(text, value.ToString());
                return;
            }

            text.Append('{');
            bool firstField = true;
            foreach (FieldInfo field in value.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                if (!firstField) text.Append(',');
                firstField = false;
                WriteString(text, field.Name);
                text.Append(':');
                Write(text, field.GetValue(value));
            }

            text.Append('}');
        }

        static void WriteString(StringBuilder text, string value)
        {
            text.Append('"');
            foreach (char c in value)
            {
                switch (c)
                {
                    case '"': text.Append("\\\""); break;
                    case '\\': text.Append("\\\\"); break;
                    case '\n': text.Append("\\n"); break;
                    case '\r': text.Append("\\r"); break;
                    case '\t': text.Append("\\t"); break;
                    default:
                        if (c < ' ') text.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        else text.Append(c);
                        break;
                }
            }

            text.Append('"');
        }
    }
}
