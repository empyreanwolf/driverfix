using WifiFix.Core;
using Xunit;

public class RelayJsonTests
{
    [Fact]
    public void Quotes_newlines_and_backslashes_are_escaped()
    {
        var j = RelayJson.Body("1.9.26", "a\"b\nc\\d\t");
        Assert.Equal("{\"version\":\"1.9.26\",\"log\":\"a\\\"b\\nc\\\\d\\t\"}", j);
        Assert.DoesNotContain("\n", j);
    }
}
