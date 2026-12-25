using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Web.Script.Serialization;

namespace LightsOut
{
    /// <summary>Reads JSON with the framework parser and writes it back indented and readable.</summary>
    public static class Json
    {
        public static Dictionary<string, object> ParseObject(string text)
        {
            var parser = new JavaScriptSerializer { MaxJsonLength = int.MaxValue, RecursionLimit = 1000 };
            var result = parser.DeserializeObject(text) as Dictionary<string, object>;
            if (result == null) throw new FormatException("The top level of the file is not a JSON object.");
            return result;
        }

        public static string Write(object value)
        {
            var sb = new StringBuilder();
            Write(sb, value, 0);
            return sb.Append('\n').ToString();
        }

        private static void Write(StringBuilder sb, object value, int depth)
        {
            var map = value as IDictionary<string, object>;
            var list = value as IEnumerable;
            if (value == null) sb.Append("null");
            else if (value is string) WriteString(sb, (string)value);
            else if (value is bool) sb.Append((bool)value ? "true" : "false");
            else if (map != null)
            {
                var first = true;
                sb.Append('{');
                foreach (var pair in map)
                {
                    NewLine(sb, depth + 1, first);
                    first = false;
                    WriteString(sb, pair.Key);
                    sb.Append(": ");
                    Write(sb, pair.Value, depth + 1);
                }
                if (!first) sb.Append('\n').Append(' ', depth * 2);
                sb.Append('}');
            }
            else if (list != null)
            {
                var first = true;
                sb.Append('[');
                foreach (var item in list)
                {
                    NewLine(sb, depth + 1, first);
                    first = false;
                    Write(sb, item, depth + 1);
                }
                if (!first) sb.Append('\n').Append(' ', depth * 2);
                sb.Append(']');
            }
            else if (value is double) sb.Append(((double)value).ToString("R", CultureInfo.InvariantCulture));
            else sb.Append(Convert.ToString(value, CultureInfo.InvariantCulture));
        }

        private static void NewLine(StringBuilder sb, int depth, bool first)
        {
            if (!first) sb.Append(',');
            sb.Append('\n').Append(' ', depth * 2);
        }

        private static void WriteString(StringBuilder sb, string s)
        {
            sb.Append('"');
            foreach (var c in s)
            {
                if (c == '"' || c == '\\') sb.Append('\\').Append(c);
                else if (c == '\n') sb.Append("\\n");
                else if (c == '\r') sb.Append("\\r");
                else if (c == '\t') sb.Append("\\t");
                else if (c < ' ') sb.Append("\\u").Append(((int)c).ToString("x4"));
                else sb.Append(c);
            }
            sb.Append('"');
        }
    }
}
