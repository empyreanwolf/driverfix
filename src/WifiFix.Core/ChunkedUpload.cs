using System;
using System.Collections.Generic;
using System.Text;

namespace WifiFix.Core
{
    /// <summary>Splits a file into chunks small enough for the relay (Vercel allows 4.5 MB bodies) and builds each JSON request.</summary>
    public static class ChunkedUpload
    {
        public const int ChunkBytes = 2500000;   // base64 grows it by a third: about 3.4 MB per request

        public static IReadOnlyList<string> Bodies(string version, string name, byte[] file)
        {
            var total = Math.Max(1, (file.Length + ChunkBytes - 1) / ChunkBytes);
            var list = new List<string>();
            for (var i = 0; i < total; i++)
            {
                var len = Math.Min(ChunkBytes, file.Length - i * ChunkBytes);
                var part = new byte[len]; Array.Copy(file, i * ChunkBytes, part, 0, len);
                list.Add("{\"version\":" + Q(version) + ",\"name\":" + Q(name) + ",\"index\":" + (i + 1) + ",\"total\":" + total + ",\"data\":\"" + Convert.ToBase64String(part) + "\"}");
            }
            return list;
        }

        static string Q(string s) => "\"" + (s ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
    }
}
