using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace WifiFix.Core
{
    public enum RunOutcome { NoWifiHardware, AlreadyWorking, Fixed, FixedRebootNeeded, NotFixed, Stopped }

    public class FixRunner
    {
        readonly IDeviceScanner _scanner;
        readonly IWifiVerifier _verifier;
        readonly PackIndex _index;
        readonly PnpUtil _pnp;
        readonly IOnlineProvider _online;
        readonly string _packRoot;
        readonly ILog _log;

        readonly MachineInfo? _machine;

        public FixRunner(IDeviceScanner scanner, IWifiVerifier verifier, PackIndex index, PnpUtil pnp,
            IOnlineProvider online, string packRoot, ILog log, MachineInfo? machine = null, bool includeAudio = false, bool includeOther = false, IHardwareInventory? inventory = null)
        {
            _inventory = inventory;
            _scanner = scanner; _verifier = verifier; _index = index; _pnp = pnp;
            _online = online; _packRoot = packRoot; _log = log; _machine = machine; _includeAudio = includeAudio; _includeOther = includeOther;
        }

        readonly bool _includeAudio, _includeOther;
        readonly IHardwareInventory? _inventory;
        /// <summary>Lets Windows finish detecting hardware after the rescan.</summary>
        public int _rescanWaitMs = 3000;

        public RunOutcome Run()
        {
            if (_machine != null) _log.Info("PC: " + _machine.Describe());
            _pnp.RescanHardware();
            if (_rescanWaitMs > 0) System.Threading.Thread.Sleep(_rescanWaitMs);
            RunCancel.Check();
            if (_inventory != null)
            {
                try { foreach (var l in HardwareReport.Build(_inventory.ScanAll())) _log.Info(l); }
                catch (Exception e) { _log.Warn("Hardware check failed: " + e.Message); }
            }
            var devices = _scanner.Scan();
            // Step 1: does this PC already have working WiFi? If so, do no WiFi work at all (no dongle install either).
            var pcWifiWorks = _verifier.AnyWifiAdapterPresent();
            if (pcWifiWorks) _log.Info("WiFi already working on this PC - skipping WiFi steps.");
            var wifi = pcWifiWorks ? new System.Collections.Generic.List<DeviceInfo>()
                                   : devices.Where(d => DeviceFilter.IsMissingWifi(d, _index)).ToList();
            // A plugged-in USB WiFi adapter with no driver: install it from the pack so the PC can get online. It is never the PC's own failure.
            foreach (var usb in pcWifiWorks ? new System.Collections.Generic.List<DeviceInfo>() : devices.Where(DeviceFilter.IsMissingUsbWifi).ToList())
            {
                RunCancel.Check();
                _log.Info("USB WiFi adapter has no driver: " + usb.Name + " " + (usb.HardwareIds.FirstOrDefault() ?? ""));
                if (TryPack(usb) == InstallResult.Failed) _log.Warn("This USB WiFi adapter's driver is not in the pack. Click Update drivers while online (LAN cable or phone tether). If it still is not found, plug the adapter into a PC where it works and click Save USB WiFi driver to stick.");
            }
            var audio = _includeAudio
                ? devices.Where(d => !wifi.Contains(d) && DeviceFilter.IsMissingAudio(d, _index)).ToList()
                : new System.Collections.Generic.List<DeviceInfo>();
            var other = _includeOther
                ? devices.Where(d => !wifi.Contains(d) && !audio.Contains(d) && !DeviceFilter.IsMissingUsbWifi(d) && DeviceFilter.IsMissingOther(d, _index)).ToList()
                : new System.Collections.Generic.List<DeviceInfo>();
            if (wifi.Count == 0 && audio.Count == 0 && other.Count == 0)
                return _verifier.AnyWifiAdapterPresent() ? RunOutcome.AlreadyWorking : RunOutcome.NoWifiHardware;

            var failed = false;
            var reboot = false;
            var tried = new System.Collections.Generic.HashSet<string>();
            var installed = new System.Collections.Generic.List<DeviceInfo>();
            var queue = wifi.Concat(audio).Concat(other).ToList();
            for (var pass = 1; pass <= 3 && queue.Count > 0; pass++)
            {
                var installedAny = false;
                foreach (var dev in queue)
                {
                    RunCancel.Check();
                    tried.Add(Key(dev));
                    _log.Info((wifi.Contains(dev) ? "Missing WiFi driver: " : audio.Contains(dev) ? "Missing audio driver: " : "Missing driver (other device): ") + dev.Name + " " + (dev.HardwareIds.FirstOrDefault() ?? ""));
                    var r = TryPack(dev);
                    if (r == InstallResult.Failed && audio.Contains(dev)) r = TryAudioInstaller();
                    if (r == InstallResult.Failed) r = TryOnline(dev);
                    if (r == InstallResult.Failed) failed = true;
                    else { installedAny = true; installed.Add(dev); }
                    if (r == InstallResult.OkRebootNeeded) reboot = true;
                }
                if (!installedAny || pass == 3) break;
                // A bus/chipset driver (e.g. Intel audio bus) creates new child devices that need their own drivers.
                _log.Info("Checking for new devices that appeared after the install...");
                _pnp.RescanHardware();
                if (_rescanWaitMs > 0) System.Threading.Thread.Sleep(_rescanWaitMs);
                RunCancel.Check();
                var again = _scanner.Scan();
                var newAudio = _includeAudio ? again.Where(d => !tried.Contains(Key(d)) && DeviceFilter.IsMissingAudio(d, _index)).ToList() : new System.Collections.Generic.List<DeviceInfo>();
                var newOther = _includeOther ? again.Where(d => !tried.Contains(Key(d)) && !newAudio.Contains(d) && DeviceFilter.IsMissingOther(d, _index) && !DeviceFilter.IsMissingUsbWifi(d)) .ToList() : new System.Collections.Generic.List<DeviceInfo>();
                audio.AddRange(newAudio); other.AddRange(newOther);
                queue = newAudio.Concat(newOther).ToList();
            }

            // Do not say "done" unless the device really has a driver now.
            if (!failed && audio.Count > 0)
            {
                _pnp.RescanHardware();
                var still = _scanner.Scan().Where(d => DeviceFilter.IsMissingAudio(d, _index) && installed.Any(i => Key(i) == Key(d))).ToList();
                if (still.Count > 0 && TryAudioInstaller() != InstallResult.Failed)
                {
                    _pnp.RescanHardware();
                    if (_rescanWaitMs > 0) System.Threading.Thread.Sleep(_rescanWaitMs);
                    still = _scanner.Scan().Where(d => DeviceFilter.IsMissingAudio(d, _index) && installed.Any(i => Key(i) == Key(d))).ToList();
                }
                foreach (var d in still) { _log.Warn("Audio still has no working driver after install: " + d.Name + " " + (d.HardwareIds.FirstOrDefault() ?? "")); failed = true; }
            }

            if (failed) return RunOutcome.NotFixed;
            if (reboot) return RunOutcome.FixedRebootNeeded;
            if (wifi.Count > 0 && !_verifier.WifiAdapterUp()) return RunOutcome.NotFixed;
            return RunOutcome.Fixed;
        }

        static string Key(DeviceInfo d) => (d.HardwareIds.FirstOrDefault() ?? "") + "|" + d.Name;

        InstallResult? _audioInstallerResult;

        /// <summary>Realtek (and similar) audio comes as an InstallShield package with no plain INF. Run its setup.exe silently once.</summary>
        InstallResult TryAudioInstaller()
        {
            if (_audioInstallerResult.HasValue) return _audioInstallerResult.Value;
            var dir = Path.Combine(_packRoot, "win10", "audio");
            string? setup = null;
            try { if (Directory.Exists(dir)) setup = Directory.GetFiles(dir, "setup.exe", SearchOption.AllDirectories).OrderBy(f => f.Length).FirstOrDefault(); } catch { }
            if (setup == null) return InstallResult.Failed;   // not remembered: the package may be downloaded later in this run
            _log.Info("Running audio installer (silent): " + setup.Substring(_packRoot.Length).TrimStart('\\', '/'));
            RunCancel.Check();
            var r = _pnp.RunInstaller(setup, "/s");
            if (r == InstallResult.Failed) _log.Warn("Audio installer failed: " + setup);
            _audioInstallerResult = r;
            return r;
        }

        InstallResult TryPack(DeviceInfo dev)
        {
            var candidates = _index.FindAll(dev.AllIds);
            if (candidates.Count == 0) { _log.Info("No match in pack."); return InstallResult.Failed; }
            foreach (var rel in candidates)
            {
                _log.Info("Installing from pack: " + rel);
                var r = _pnp.Install(Path.Combine(_packRoot, rel.Replace('/', Path.DirectorySeparatorChar)));
                if (r != InstallResult.Failed) return r;
                _log.Warn("Pack install failed: " + rel);
            }
            return InstallResult.Failed;
        }

        InstallResult TryOnline(DeviceInfo dev)
        {
            if (!_online.HasInternet()) { _log.Warn("No internet. Connect a LAN cable, phone tether or a USB WiFi adapter that already has its driver, then run again."); return InstallResult.Failed; }
            var work = Path.Combine(Path.GetTempPath(), "wififix_" + Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(work);
                var folder = _online.Download(dev, work);
                if (folder == null) { _log.Warn("Online search found no driver."); return InstallResult.Failed; }
                var result = InstallResult.Failed;
                foreach (var inf in Directory.GetFiles(folder, "*.inf", SearchOption.AllDirectories))
                {
                    var r = _pnp.Install(inf);
                    if (r == InstallResult.OkRebootNeeded) result = r;
                    else if (r == InstallResult.Ok && result == InstallResult.Failed) result = r;
                }
                if (result != InstallResult.Failed) SaveBack(dev, folder);
                return result;
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception e) { _log.Warn("Online install error: " + e.Message); return InstallResult.Failed; }
            finally { try { Directory.Delete(work, true); } catch { } }
        }

        void SaveBack(DeviceInfo dev, string folder)
        {
            try
            {
                var name = Regex.Replace(dev.HardwareIds.FirstOrDefault() ?? "device", "[^A-Za-z0-9]+", "_");
                var destRel = "win10/downloaded/" + name;
                var dest = Path.Combine(_packRoot, "win10", "downloaded", name);
                Directory.CreateDirectory(dest);
                foreach (var f in Directory.GetFiles(folder, "*", SearchOption.AllDirectories))
                {
                    var target = Path.Combine(dest, f.Substring(folder.Length).TrimStart('\\', '/'));
                    Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                    File.Copy(f, target, true);
                }
                foreach (var inf in Directory.GetFiles(dest, "*.inf", SearchOption.AllDirectories))
                {
                    var rel = destRel + inf.Substring(dest.Length).Replace('\\', '/');
                    _index.Add(rel, InfParser.GetHardwareIds(File.ReadAllText(inf)));
                }
                _index.Save(Path.Combine(_packRoot, "index.json"));
                _log.Info("Saved driver to pack: " + destRel);
            }
            catch (Exception e) { _log.Warn("Could not save driver back to the stick: " + e.Message); }
        }
    }
}
