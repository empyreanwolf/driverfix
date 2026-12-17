using WifiFix.Core;
using Xunit;

public class MachineInfoTests
{
    [Fact]
    public void Describe_shows_the_model_and_never_the_serial_number()
    {
        var m = new MachineInfo("Acer", "TravelMate P214-53", "NXABC123456789");
        var text = m.Describe();
        Assert.Contains("TravelMate P214-53", text);
        Assert.DoesNotContain("NXABC123456789", text);
        Assert.DoesNotContain("S/N", text);
    }
}
