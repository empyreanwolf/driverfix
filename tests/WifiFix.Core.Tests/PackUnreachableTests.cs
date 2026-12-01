using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using WifiFix.Core;
using Xunit;

public class PackUnreachableTests
{
    class DeadNetwork : ICatalogSource
    {
        public int Calls;
        public CatalogRow? FindBest(string id) { Calls++; throw new WebException("The remote name could not be resolved: 'www.catalog.update.microsoft.com'", WebExceptionStatus.NameResolutionFailure); }
        public IReadOnlyList<CatalogRow> Search(string q) { Calls++; throw new WebException("The remote name could not be resolved", WebExceptionStatus.NameResolutionFailure); }
        public void Download(string u, string f) { }
    }
    class Log : ILog { public List<string> Warns = new(); public List<string> Infos = new(); public void Info(string m) => Infos.Add(m); public void Warn(string m) => Warns.Add(m); }
    static string Tmp() { var d = Path.Combine(Path.GetTempPath(), "pu_" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(d); return d; }

    [Fact]
    public void Named_chip_run_stops_after_first_unreachable_error_and_says_so_once()
    {
        var cat = new DeadNetwork(); var log = new Log();
        var chips = Enumerable.Range(0, 20).Select(i => new KnownChip("Realtek", "chip" + i, new[] { @"PCI\VEN_10EC&DEV_" + i })).ToList();
        var r = new PackUpdater(cat, log).Run(Tmp(), chips);
        Assert.Equal(1, cat.Calls);
        Assert.Equal(1, log.Warns.Count(w => w.Contains("Cannot reach")));
        Assert.Equal(1, r.Errors);
    }

    [Fact]
    public void Sweep_stops_after_first_unreachable_error()
    {
        var cat = new DeadNetwork(); var log = new Log();
        new PackUpdater(cat, log).Sweep(Tmp(), SweepQueries.All);
        Assert.Equal(1, cat.Calls);
        Assert.Equal(1, log.Warns.Count(w => w.Contains("Cannot reach")));
    }
}
