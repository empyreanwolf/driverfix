using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using WifiFix.Core;
using Xunit;

public class DriverHarvesterTests
{
    class FakeSource : IInstalledDriverSource
    {
        public List<InstalledDriver> Drivers = new();
        public IReadOnlyList<InstalledDriver> UsbNetDrivers() => Drivers;
    }

    /// <summary>Pretends to be pnputil /export-driver: writes an INF + SYS into the target folder.</summary>
    class ExportRunner : IProcessRunner
    {
        public List<string> Calls = new();
        public int Exit;
        public ProcessResult Run(string exe, string args)
        {
            Calls.Add(exe + " " + args);
            var q1 = args.IndexOf('"'); var dir = args.Substring(q1 + 1, args.LastIndexOf('"') - q1 - 1);
            // Like the real pnputil: the target folder must already exist.
            if (!Directory.Exists(dir)) return new ProcessResult(1, "Missing or invalid target directory.");
            if (Exit != 0) return new ProcessResult(Exit, "failed");
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "zt9101d_drv.inf"), "x");
            File.WriteAllText(Path.Combine(dir, "zt9101d_drv.sys"), "y");
            return new ProcessResult(0, "ok");
        }
    }

    class Log : ILog { public List<string> Lines = new(); public void Info(string m) => Lines.Add(m); public void Warn(string m) => Lines.Add("WARN " + m); }

    static string Root() { var d = Path.Combine(Path.GetTempPath(), "dh_" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(d); return d; }
    static InstalledDriver Zt(string inf = "oem12.inf") => new("USB 802.11N Wireless USB Adapter", inf, new[] { @"USB\VID_350B&PID_9101" });

    [Fact]
    public void Exports_the_driver_into_pack_and_makes_a_zip_to_publish()
    {
        var root = Root(); var run = new ExportRunner(); var src = new FakeSource(); src.Drivers.Add(Zt());
        var r = new DriverHarvester(src, run, new Log()).Harvest(root);
        Assert.Equal(1, r.Saved);
        var inf = Directory.GetFiles(Path.Combine(root, "win10", "harvested"), "zt9101d_drv.inf", SearchOption.AllDirectories);
        Assert.Single(inf);
        Assert.Contains("/export-driver oem12.inf", run.Calls[0]);
        var zip = Assert.Single(r.Zips);
        Assert.True(File.Exists(zip));
        using var z = ZipFile.OpenRead(zip);
        Assert.Contains(z.Entries, e => e.Name == "zt9101d_drv.sys");
    }

    [Fact]
    public void Already_saved_driver_is_skipped()
    {
        var root = Root(); var src = new FakeSource(); src.Drivers.Add(Zt());
        var h = new DriverHarvester(src, new ExportRunner(), new Log());
        h.Harvest(root);
        var r = h.Harvest(root);
        Assert.Equal(0, r.Saved); Assert.Equal(1, r.Skipped);
    }

    [Fact]
    public void Already_saved_driver_still_gets_its_zip()
    {
        var root = Root(); var src = new FakeSource(); src.Drivers.Add(Zt());
        var h = new DriverHarvester(src, new ExportRunner(), new Log());
        h.Harvest(root);
        Directory.Delete(Path.Combine(root, "to-publish"), true);
        var r = h.Harvest(root);
        Assert.Equal(1, r.Skipped);
        Assert.Single(r.Zips);
        Assert.True(File.Exists(r.Zips[0]));
    }

    [Fact]
    public void Failed_export_is_counted_and_leaves_nothing_behind()
    {
        var root = Root(); var src = new FakeSource(); src.Drivers.Add(Zt());
        var r = new DriverHarvester(src, new ExportRunner { Exit = 1 }, new Log()).Harvest(root);
        Assert.Equal(1, r.Failed); Assert.Equal(0, r.Saved);
        Assert.False(Directory.Exists(Path.Combine(root, "win10", "harvested")) && Directory.GetFiles(Path.Combine(root, "win10", "harvested"), "*", SearchOption.AllDirectories).Any());
    }

    [Fact]
    public void Inbox_microsoft_drivers_are_not_exported()
    {
        var root = Root(); var run = new ExportRunner(); var src = new FakeSource();
        src.Drivers.Add(new InstalledDriver("Some NIC", "netrtwlane.inf", new[] { @"USB\VID_0BDA&PID_8179" }));
        var r = new DriverHarvester(src, run, new Log()).Harvest(root);
        Assert.Empty(run.Calls); Assert.Equal(0, r.Saved);
    }

    [Fact]
    public void Touchpad_driver_from_an_oem_package_is_exported_too()
    {
        var root = Root(); var run = new ExportRunner(); var src = new FakeSource();
        src.Drivers.Add(new InstalledDriver("ELAN Touchpad", "oem55.inf", new[] { @"ACPI\ELAN0000" }));
        var r = new DriverHarvester(src, run, new Log()).Harvest(root);
        Assert.Equal(1, r.Saved);
        Assert.Contains("/export-driver oem55.inf", run.Calls[0]);
    }
}
