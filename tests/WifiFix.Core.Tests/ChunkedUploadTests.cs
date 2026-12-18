using System;
using System.Linq;
using System.Text.RegularExpressions;
using WifiFix.Core;
using Xunit;

public class ChunkedUploadTests
{
    [Fact]
    public void Small_file_is_one_chunk()
    {
        var b = ChunkedUpload.Bodies("1.9.31", "a.zip", new byte[10]);
        Assert.Single(b);
        Assert.Contains("\"index\":1,\"total\":1", b[0]);
    }

    [Fact]
    public void Large_file_splits_and_reassembles_exactly()
    {
        var data = new byte[ChunkedUpload.ChunkBytes * 2 + 123];
        new Random(1).NextBytes(data);
        var b = ChunkedUpload.Bodies("1.9.31", "big.zip", data);
        Assert.Equal(3, b.Count);
        var joined = b.SelectMany(x => Convert.FromBase64String(Regex.Match(x, "\"data\":\"([^\"]+)\"").Groups[1].Value)).ToArray();
        Assert.Equal(data, joined);
        Assert.All(b, x => Assert.True(x.Length < 4000000));
    }
}
