using System.Text.RegularExpressions;

namespace WifiFix.Core
{
    /// <summary>Removes personal details from log text before it is copied or sent. Hardware IDs and the model are kept.</summary>
    public static class LogRedactor
    {
        static readonly Regex UserPath = new Regex(@"(?i)(C:\\Users\\)[^\\\r\n]+");
        static readonly Regex Serial = new Regex(@"(?i)S/N\s*[A-Z0-9-]+");

        public static string Redact(string text) =>
            Serial.Replace(UserPath.Replace(text ?? "", @"$1<user>"), "S/N removed");
    }
}
