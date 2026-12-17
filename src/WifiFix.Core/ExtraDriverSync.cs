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
                var audioDest = Path.Combine(packRoot, "win10", "audio", name);
                if (Directory.Exists(dest) && Directory.GetFiles(dest, "*.inf", SearchOption.AllDirectories).Length > 0) continue;
                if (Directory.Exists(audioDest) && Directory.GetFiles(audioDest, "setup.exe", SearchOption.AllDirectories).Length > 0) continue;
                var tmp = Path.Combine(Path.GetTempPath(), "dfx_" + Guid.NewGuid().ToString("N") + ".zip");
                try
                {
                    fetch.GetFile(BaseUrl + line, tmp);
                    var got = Extract(tmp, dest, audioDest);
                    if (got == null) { log.Warn("Extra driver " + line + " has no INF or setup.exe; skipped."); continue; }
                    dest = got;
                    added++; log.Info("Downloaded extra driver: " + name);
                }
                catch (OperationCanceledException) { throw; }
                catch (Exception e) { log.Warn("Extra driver " + line + ": " + e.Message); try { Directory.Delete(dest, true); } catch { } }
                finally { try { File.Delete(tmp); } catch { } }
            }
            return added;
        }

        /// <summary>Extracts to dest when the zip has an INF, or to installerDest when it only has a setup.exe (vendor installer). Returns the folder used, or null.</summary>
        static string? Extract(string zip, string dest, string installerDest)
        {
            var full = Path.GetFullPath(dest).TrimEnd('\\', '/') + Path.DirectorySeparatorChar;
            using (var z = ZipFile.OpenRead(zip))
            {
                foreach (var e in z.Entries)
                {
                    var target = Path.GetFullPath(Path.Combine(dest, e.FullName));
                    if (!target.StartsWith(full, StringComparison.OrdinalIgnoreCase)) return null;   // zip-slip
                }
                var hasSetup = z.Entries.Any(e => e.Name.Equals("setup.exe", StringComparison.OrdinalIgnoreCase));
                if (hasSetup) dest = installerDest;   // vendor installer package (it may also hold INFs, but setup.exe is how it installs)
                else if (!z.Entries.Any(e => e.FullName.EndsWith(".inf", StringComparison.OrdinalIgnoreCase))) return null;
                foreach (var e in z.Entries)
                {
                    if (e.Name.Length == 0) continue;
                    var target = Path.GetFullPath(Path.Combine(dest, e.FullName));
                    Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                    e.ExtractToFile(target, true);
                }
            }
            return dest;
        }
    }
}
