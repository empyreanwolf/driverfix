using System.Text;

namespace WifiFix.Core
{
    /// <summary>Builds the JSON body the log relay expects: {"version": "...", "log": "..."}.</summary>
    public static class RelayJson
    {
        public static string Body(string version, string log) =>
            "{\"version\":" + Str(version ?? "") + ",\"log\":" + Str(log ?? "") + "}";

        static string Str(string s)
        {
            var sb = new StringBuilder("\"");
            foreach (var c in s)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 0x20) sb.Append("\\u" + ((int)c).ToString("x4"));
                        else sb.Append(c);
                        break;
                }
            }
            return sb.Append('"').ToString();
        }
    }
}
