using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using WifiFix.Core;
using Xunit;

public class ExtraDriverSyncTests
{
    class Fetcher : ITextFetcher
    {
        public string? Index; public bool IndexMissing; public Dictionary<string, byte[]> Files = new(); public List<string> Got = new();
        public string GetText(string url) { if (IndexMissing || Index == null) throw new System.Net.WebException("404"); return Index; }
        public void GetFile(string url, string path) { Got.Add(url); File.WriteAllBytes(path, Files[Path.GetFileName(new Uri(url).AbsolutePath)]); }
    }
    class Log : ILog { public List<string> Lines = new(); public void Info(string m) => Lines.Add(m); public void Warn(string m) => Lines.Add("WARN " + m); }

    static string Root() { var d = Path.Combine(Path.GetTempPath(), "es_" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(d); return d; }

    static byte[] Zip(params (string name, string text)[] files)
    {
        using var ms = new MemoryStream();
        using (var z = new ZipArchive(ms, ZipArchiveMode.Create, true)) foreach (var (n, t) in files) { var e = z.CreateEntry(n); using var w = new StreamWriter(e.Open()); w.Write(t); }
        return ms.ToArray();
    }

    [Fact]
    public void Downloads_and_extracts_listed_driver()
    {
        var root = Root(); var f = new Fetcher { Index = "ztop-zt9101.zip\r\n" };
        f.Files["ztop-zt9101.zip"] = Zip(("zt9101d_drv.inf", "x"), ("zt9101d_drv.sys", "y"));
        var n = new ExtraDriverSync().Run(root, f, new Log());
        Assert.Equal(1, n);
        Assert.True(File.Exists(Path.Combine(root, "win10", "extra", "ztop-zt9101", "zt9101d_drv.inf")));
    }

    [Fact]
    public void Already_present_driver_is_not_downloaded_again()
    {
        var root = Root(); var f = new Fetcher { Index = "ztop-zt9101.zip" };
        f.Files["ztop-zt9101.zip"] = Zip(("a.inf", "x"));
        var s = new ExtraDriverSync();
        s.Run(root, f, new Log());
        Assert.Equal(0, s.Run(root, f, new Log()));
        Assert.Single(f.Got);
    }

    [Fact]
    public void Missing_index_is_not_an_error()
    {
        var log = new Log();
        Assert.Equal(0, new ExtraDriverSync().Run(Root(), new Fetcher { IndexMissing = true }, log));
        Assert.DoesNotContain(log.Lines, l => l.StartsWith("WARN"));
    }

    [Fact]
    public void Zip_without_inf_is_rejected()
    {
        var root = Root(); var f = new Fetcher { Index = "bad.zip" }; f.Files["bad.zip"] = Zip(("readme.txt", "x"));
        Assert.Equal(0, new ExtraDriverSync().Run(root, f, new Log()));
        Assert.False(Directory.Exists(Path.Combine(root, "win10", "extra", "bad")));
    }

    [Fact]
    public void Path_traversal_entry_is_rejected()
    {
        var root = Root(); var f = new Fetcher { Index = "evil.zip" }; f.Files["evil.zip"] = Zip(("../../evil.inf", "x"));
        Assert.Equal(0, new ExtraDriverSync().Run(root, f, new Log()));
        Assert.False(File.Exists(Path.Combine(root, "evil.inf")));
    }

    [Fact]
    public void Unsafe_names_in_index_are_ignored()
    {
        var f = new Fetcher { Index = "..\\x.zip\r\nhttp://evil/x.zip\r\n" };
        Assert.Equal(0, new ExtraDriverSync().Run(Root(), f, new Log()));
        Assert.Empty(f.Got);
    }

    [Fact]
    public void Installer_zip_with_setup_exe_goes_to_audio_folder()
    {
        var root = Root(); var f = new Fetcher { Index = "Audio_Realtek_6.0.9652.1_W11x64.zip" };
        f.Files["Audio_Realtek_6.0.9652.1_W11x64.zip"] = Zip(("setup.exe", "x"), ("data1.cab", "y"), ("Win64/a.inf", "z"));
        var s = new ExtraDriverSync();
        Assert.Equal(1, s.Run(root, f, new Log()));
        Assert.True(File.Exists(Path.Combine(root, "win10", "audio", "Audio_Realtek_6.0.9652.1_W11x64", "setup.exe")));
        Assert.Equal(0, s.Run(root, f, new Log()));
    }
}
