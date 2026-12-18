using System;
using System.IO;
using WifiFix.Core;
using Xunit;

public class AppSettingsTests
{
    static string Tmp() => Path.Combine(Path.GetTempPath(), "as_" + Guid.NewGuid().ToString("N") + ".ini");

    [Fact]
    public void Nothing_saved_gives_null()
    {
        Assert.Null(AppSettings.Load(Tmp()).GetBool("audio"));
    }

    [Fact]
    public void Saved_choices_are_read_back_including_unchecked()
    {
        var p = Tmp();
        var s = AppSettings.Load(p); s.SetBool("autoupdate", false); s.SetBool("audio", true); s.Save(p);
        var r = AppSettings.Load(p);
        Assert.False(r.GetBool("autoupdate"));
        Assert.True(r.GetBool("audio"));
        Assert.Null(r.GetBool("other"));
    }

    [Fact]
    public void Unwritable_path_does_not_throw()
    {
        var s = new AppSettings(); s.SetBool("a", true);
        s.Save(Path.Combine(Path.GetTempPath(), "no_such_dir_" + Guid.NewGuid().ToString("N"), "x.ini"));
    }
}
