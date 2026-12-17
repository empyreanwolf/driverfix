using WifiFix.Core;
using Xunit;

public class LogRedactorTests
{
    [Fact]
    public void Serial_numbers_and_user_names_are_removed_and_hardware_ids_kept()
    {
        var text = "PC: Acer TravelMate P214 (S/N NXABC123)\r\nUSB\\VID_350B&PID_9101\r\nC:\\Users\\Alice Tan\\Downloads\\x.log";
        var r = LogRedactor.Redact(text);
        Assert.DoesNotContain("NXABC123", r);
        Assert.DoesNotContain("Alice", r);
        Assert.Contains("USB\\VID_350B&PID_9101", r);
        Assert.Contains("TravelMate P214", r);
    }
}
