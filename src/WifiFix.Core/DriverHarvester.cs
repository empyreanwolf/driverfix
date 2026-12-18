using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.RegularExpressions;

namespace WifiFix.Core
{
    /// <summary>A third-party (oemNN.inf) driver that Windows has installed for a USB network device.</summary>
    public record InstalledDriver(string DeviceName, string InfName, IReadOnlyList<string> HardwareIds);

    public interface IInstalledDriverSource { IReadOnlyList<InstalledDriver> UsbNetDrivers(); }

    public record HarvestResult(int Saved, int Skipped, int Failed, IReadOnlyList<string> Zips);

    /// <summary>
    /// On a PC where a USB WiFi dongle already works, copies its driver out of Windows into the pack (win10\harvested)
    /// and makes a zip in to-publish\ that can be committed to GitHub for every other stick.
    /// </summary>
    public class DriverHarvester
    {
        readonly IInstalledDriverSource _src; readonly IProcessRunner _run; readonly ILog _log;
        public DriverHarvester(IInstalledDriverSource src, IProcessRunner run, ILog log) { _src = src; _run = run; _log = log; }

        public HarvestResult Harvest(string packRoot)
        {
            int saved = 0, skipped = 0, failed = 0; var zips = new List<string>();
            foreach (var d in _src.UsbNetDrivers().Where(x => x.InfName.StartsWith("oem", StringComparison.OrdinalIgnoreCase)).GroupBy(x => x.InfName, StringComparer.OrdinalIgnoreCase).Select(g => g.First()))   // one package once, even if several devices use it
            {
                var name = KnownChips.SafeName(d.DeviceName) + "_" + Path.GetFileNameWithoutExtension(d.InfName);
                var dest = Path.Combine(packRoot, "win10", "harvested", name);
                if (Directory.Exists(dest) && Directory.GetFiles(dest, "*.inf", SearchOption.AllDirectories).Length > 0)
                {
                    // Already on the stick: still make sure the zip to publish exists.
                    var existingZip = Path.Combine(packRoot, "to-publish", name + ".zip");
                    if (!File.Exists(existingZip)) { Directory.CreateDirectory(Path.GetDirectoryName(existingZip)!); ZipFile.CreateFromDirectory(dest, existingZip); zips.Add(existingZip); }
                    skipped++; _log.Info("Already saved: " + d.DeviceName + (zips.Count > 0 ? " (zip ready in to-publish)" : "")); continue;
                }
                var tmp = Path.Combine(Path.GetTempPath(), "dfx_" + Guid.NewGuid().ToString("N"));
                try
                {
                    Directory.CreateDirectory(tmp);   // pnputil refuses a target folder that does not exist yet
                    var r = _run.Run("pnputil", "/export-driver " + d.InfName + " \"" + tmp + "\"");
                    if (r.ExitCode != 0 || !Directory.Exists(tmp) || Directory.GetFiles(tmp, "*.inf").Length == 0)
                    { failed++; _log.Warn("Could not export " + d.DeviceName + " (" + d.InfName + "): " + r.Output.Trim()); continue; }
                    Copy(tmp, dest);
                    var pub = Path.Combine(packRoot, "to-publish");
                    Directory.CreateDirectory(pub);
                    var zip = Path.Combine(pub, name + ".zip");
                    if (File.Exists(zip)) File.Delete(zip);
                    ZipFile.CreateFromDirectory(dest, zip);
                    zips.Add(zip); saved++;
                    _log.Info("Saved driver: " + d.DeviceName + " -> " + dest);
                }
                catch (OperationCanceledException) { throw; }
                catch (Exception e) { failed++; _log.Warn("Could not save " + d.DeviceName + ": " + e.Message); }
                finally { try { Directory.Delete(tmp, true); } catch { } }
            }
            return new HarvestResult(saved, skipped, failed, zips);
        }

        static void Copy(string from, string to)
        {
            Directory.CreateDirectory(to);
            foreach (var f in Directory.GetFiles(from, "*", SearchOption.AllDirectories))
            {
                var t = Path.Combine(to, f.Substring(from.Length).TrimStart('\\', '/'));
                Directory.CreateDirectory(Path.GetDirectoryName(t)!);
                File.Copy(f, t, true);
            }
        }
    }
}
