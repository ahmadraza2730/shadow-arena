using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace ShadowArena
{
    public static class Json
    {
        public static object Parse(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return null;
            }
            JsonReader reader = new JsonReader(text);
            try
            {
                return reader.ReadValue();
            }
            catch (Exception)
            {
                return null;
            }
        }

        public static string Write(object value)
        {
            StringBuilder builder = new StringBuilder(256);
            WriteValue(builder, value);
            return builder.ToString();
        }

        static void WriteValue(StringBuilder builder, object value)
        {
            if (value == null)
            {
                builder.Append("null");
                return;
            }
            string text = value as string;
            if (text != null)
            {
                WriteString(builder, text);
                return;
            }
            if (value is bool)
            {
                if ((bool)value)
                {
                    builder.Append("true");
                }
                else
                {
                    builder.Append("false");
                }
                return;
            }
            if (value is int || value is long || value is short || value is byte)
            {
                builder.Append(Convert.ToInt64(value).ToString(CultureInfo.InvariantCulture));
                return;
            }
            if (value is float || value is double)
            {
                double number = Convert.ToDouble(value);
                if (double.IsNaN(number) || double.IsInfinity(number))
                {
                    number = 0.0;
                }
                builder.Append(number.ToString("0.####", CultureInfo.InvariantCulture));
                return;
            }
            IDictionary dictionary = value as IDictionary;
            if (dictionary != null)
            {
                builder.Append('{');
                bool first = true;
                foreach (DictionaryEntry entry in dictionary)
                {
                    if (!first)
                    {
                        builder.Append(',');
                    }
                    first = false;
                    WriteString(builder, entry.Key.ToString());
                    builder.Append(':');
                    WriteValue(builder, entry.Value);
                }
                builder.Append('}');
                return;
            }
            IEnumerable list = value as IEnumerable;
            if (list != null)
            {
                builder.Append('[');
                bool first = true;
                foreach (object item in list)
                {
                    if (!first)
                    {
                        builder.Append(',');
                    }
                    first = false;
                    WriteValue(builder, item);
                }
                builder.Append(']');
                return;
            }
            WriteString(builder, value.ToString());
        }

        static void WriteString(StringBuilder builder, string text)
        {
            builder.Append('"');
            foreach (char character in text)
            {
                if (character == '"')
                {
                    builder.Append("\\\"");
                }
                else if (character == '\\')
                {
                    builder.Append("\\\\");
                }
                else if (character == '\n')
                {
                    builder.Append("\\n");
                }
                else if (character == '\r')
                {
                    builder.Append("\\r");
                }
                else if (character == '\t')
                {
                    builder.Append("\\t");
                }
                else if (character < 32)
                {
                    builder.Append("\\u");
                    builder.Append(((int)character).ToString("x4"));
                }
                else
                {
                    builder.Append(character);
                }
            }
            builder.Append('"');
        }

        public static Dictionary<string, object> Dict(object value)
        {
            Dictionary<string, object> dictionary = value as Dictionary<string, object>;
            if (dictionary == null)
            {
                return new Dictionary<string, object>();
            }
            return dictionary;
        }

        public static List<object> List(object value)
        {
            List<object> list = value as List<object>;
            if (list == null)
            {
                return new List<object>();
            }
            return list;
        }

        public static object Get(Dictionary<string, object> dictionary, string key)
        {
            object value;
            if (dictionary != null && dictionary.TryGetValue(key, out value))
            {
                return value;
            }
            return null;
        }

        public static float Float(object value, float fallback)
        {
            if (value == null)
            {
                return fallback;
            }
            if (value is double)
            {
                return (float)(double)value;
            }
            if (value is float)
            {
                return (float)value;
            }
            if (value is int || value is long)
            {
                return Convert.ToSingle(value);
            }
            if (value is bool)
            {
                if ((bool)value)
                {
                    return 1f;
                }
                return 0f;
            }
            float parsed;
            if (float.TryParse(value.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out parsed))
            {
                return parsed;
            }
            return fallback;
        }

        public static float Float(object value)
        {
            return Float(value, 0f);
        }

        public static int Int(object value, int fallback)
        {
            if (value == null)
            {
                return fallback;
            }
            return (int)Math.Round(Float(value, fallback));
        }

        public static int Int(object value)
        {
            return Int(value, 0);
        }

        public static bool Bool(object value, bool fallback)
        {
            if (value == null)
            {
                return fallback;
            }
            if (value is bool)
            {
                return (bool)value;
            }
            return Float(value, 0f) != 0f;
        }

        public static string Str(object value, string fallback)
        {
            if (value == null)
            {
                return fallback;
            }
            return value.ToString();
        }

        public static string Str(object value)
        {
            return Str(value, "");
        }

        class JsonReader
        {
            readonly string text;
            int index;

            public JsonReader(string source)
            {
                text = source;
                index = 0;
            }

            void SkipWhitespace()
            {
                while (index < text.Length && char.IsWhiteSpace(text[index]))
                {
                    index++;
                }
            }

            public object ReadValue()
            {
                SkipWhitespace();
                if (index >= text.Length)
                {
                    throw new FormatException("end of text");
                }
                char character = text[index];
                if (character == '{')
                {
                    return ReadObject();
                }
                if (character == '[')
                {
                    return ReadArray();
                }
                if (character == '"')
                {
                    return ReadString();
                }
                if (character == 't')
                {
                    index += 4;
                    return true;
                }
                if (character == 'f')
                {
                    index += 5;
                    return false;
                }
                if (character == 'n')
                {
                    index += 4;
                    return null;
                }
                return ReadNumber();
            }

            Dictionary<string, object> ReadObject()
            {
                Dictionary<string, object> result = new Dictionary<string, object>();
                index++;
                SkipWhitespace();
                if (index < text.Length && text[index] == '}')
                {
                    index++;
                    return result;
                }
                while (index < text.Length)
                {
                    SkipWhitespace();
                    string key = ReadString();
                    SkipWhitespace();
                    index++;
                    object value = ReadValue();
                    result[key] = value;
                    SkipWhitespace();
                    if (index < text.Length && text[index] == ',')
                    {
                        index++;
                        continue;
                    }
                    if (index < text.Length && text[index] == '}')
                    {
                        index++;
                        break;
                    }
                    throw new FormatException("bad object");
                }
                return result;
            }

            List<object> ReadArray()
            {
                List<object> result = new List<object>();
                index++;
                SkipWhitespace();
                if (index < text.Length && text[index] == ']')
                {
                    index++;
                    return result;
                }
                while (index < text.Length)
                {
                    result.Add(ReadValue());
                    SkipWhitespace();
                    if (index < text.Length && text[index] == ',')
                    {
                        index++;
                        continue;
                    }
                    if (index < text.Length && text[index] == ']')
                    {
                        index++;
                        break;
                    }
                    throw new FormatException("bad array");
                }
                return result;
            }

            string ReadString()
            {
                if (text[index] != '"')
                {
                    throw new FormatException("expected string");
                }
                index++;
                StringBuilder builder = new StringBuilder();
                while (index < text.Length)
                {
                    char character = text[index];
                    index++;
                    if (character == '"')
                    {
                        return builder.ToString();
                    }
                    if (character != '\\')
                    {
                        builder.Append(character);
                        continue;
                    }
                    char escaped = text[index];
                    index++;
                    if (escaped == 'n')
                    {
                        builder.Append('\n');
                    }
                    else if (escaped == 't')
                    {
                        builder.Append('\t');
                    }
                    else if (escaped == 'r')
                    {
                        builder.Append('\r');
                    }
                    else if (escaped == 'b')
                    {
                        builder.Append('\b');
                    }
                    else if (escaped == 'f')
                    {
                        builder.Append('\f');
                    }
                    else if (escaped == 'u')
                    {
                        string hex = text.Substring(index, 4);
                        builder.Append((char)int.Parse(hex, NumberStyles.HexNumber));
                        index += 4;
                    }
                    else
                    {
                        builder.Append(escaped);
                    }
                }
                throw new FormatException("unterminated string");
            }

            object ReadNumber()
            {
                int start = index;
                while (index < text.Length)
                {
                    char character = text[index];
                    bool numeric = char.IsDigit(character) || character == '-' || character == '+' || character == '.' || character == 'e' || character == 'E';
                    if (!numeric)
                    {
                        break;
                    }
                    index++;
                }
                string number = text.Substring(start, index - start);
                double value;
                if (!double.TryParse(number, NumberStyles.Float, CultureInfo.InvariantCulture, out value))
                {
                    throw new FormatException("bad number");
                }
                return value;
            }
        }
    }
}
