using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.RegularExpressions;

namespace WifiFix.Core
{
    public interface ITextFetcher { string GetText(string url); void GetFile(string url, string path); }

    /// <summary>
    /// Drivers Microsoft's catalog does not have (e.g. ZTOP USB dongles) are kept in the repo under drivers-extra/
    /// (index.txt lists the zips). Update drivers pulls any the stick does not have yet into win10\extra.
    /// </summary>
    public class ExtraDriverSync
    {
        public static string BaseUrl => "https://raw.githubusercontent.com/" + AppInfo.Repo + "/main/drivers-extra/";
        static readonly Regex SafeZip = new Regex(@"^[A-Za-z0-9][A-Za-z0-9._-]*\.zip$");

        /// <summary>Returns how many new driver packages were added to the pack.</summary>
        public int Run(string packRoot, ITextFetcher fetch, ILog log)
        {
            string index;
            try { index = fetch.GetText(BaseUrl + "index.txt?t=" + DateTime.UtcNow.Ticks); }
            catch (System.Net.WebException) { return 0; }   // nothing published yet, or no route: the catalog update reports connectivity
            var added = 0;
            foreach (var line in index.Replace("\r", "").Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0))
            {
                if (!SafeZip.IsMatch(line)) { log.Warn("Ignored extra-driver entry: " + line); continue; }
                var name = Path.GetFileNameWithoutExtension(line);
                var dest = Path.Combine(packRoot, "win10", "extra", name);
                if (Directory.Exists(dest) && Directory.GetFiles(dest, "*.inf", SearchOption.AllDirectories).Length > 0) continue;
                var tmp = Path.Combine(Path.GetTempPath(), "dfx_" + Guid.NewGuid().ToString("N") + ".zip");
                try
                {
                    fetch.GetFile(BaseUrl + line, tmp);
                    if (!Extract(tmp, dest)) { log.Warn("Extra driver " + line + " has no INF; skipped."); continue; }
                    added++; log.Info("Downloaded extra driver: " + name);
                }
                catch (OperationCanceledException) { throw; }
                catch (Exception e) { log.Warn("Extra driver " + line + ": " + e.Message); try { Directory.Delete(dest, true); } catch { } }
                finally { try { File.Delete(tmp); } catch { } }
            }
            return added;
        }

        static bool Extract(string zip, string dest)
        {
            var full = Path.GetFullPath(dest).TrimEnd('\\', '/') + Path.DirectorySeparatorChar;
            using (var z = ZipFile.OpenRead(zip))
            {
                foreach (var e in z.Entries)
                {
                    var target = Path.GetFullPath(Path.Combine(dest, e.FullName));
                    if (!target.StartsWith(full, StringComparison.OrdinalIgnoreCase)) return false;   // zip-slip
                }
                if (!z.Entries.Any(e => e.FullName.EndsWith(".inf", StringComparison.OrdinalIgnoreCase))) return false;
                foreach (var e in z.Entries)
                {
                    if (e.Name.Length == 0) continue;
                    var target = Path.GetFullPath(Path.Combine(dest, e.FullName));
                    Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                    e.ExtractToFile(target, true);
                }
            }
            return true;
        }
    }
}
