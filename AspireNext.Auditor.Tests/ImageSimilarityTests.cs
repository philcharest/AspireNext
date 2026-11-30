using AspireNext.Auditor.Similarity;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;

namespace AspireNext.Auditor.Tests;

public class ImageSimilarityTests
{
    // Deterministic structured image: seeded blocky noise so different seeds are unrelated compositions.
    private static Image<Rgba32> Make(int seed, int w = 400, int h = 500)
    {
        var rng = new Random(seed);
        var image = new Image<Rgba32>(w, h);
        const int block = 25;
        for (var by = 0; by < h / block; by++)
            for (var bx = 0; bx < w / block; bx++)
            {
                var c = new Rgba32((byte)rng.Next(256), (byte)rng.Next(256), (byte)rng.Next(256));
                for (var y = by * block; y < (by + 1) * block; y++)
                    for (var x = bx * block; x < (bx + 1) * block; x++)
                        image[x, y] = c;
            }
        return image;
    }

    [Fact]
    public void IdenticalImages_Score100()
    {
        using var a = Make(1);
        Assert.Equal(100, ImageSimilarity.MatchPercent(a, a), 1);
    }

    [Fact]
    public void ResizedCopy_StaysWellAboveThreshold()
    {
        using var a = Make(1);
        using var b = a.Clone(c => c.Resize(200, 250));
        Assert.True(ImageSimilarity.MatchPercent(a, b) > 80);
    }

    [Fact]
    public void MirroredCopy_IsStillDetected()
    {
        using var a = Make(1);
        using var b = a.Clone(c => c.Flip(FlipMode.Horizontal));
        Assert.True(ImageSimilarity.MatchPercent(a, b) > 80);
    }

    [Fact]
    public void UnrelatedImages_ScoreBelowDefaultThreshold()
    {
        for (var seed = 2; seed < 12; seed++)
        {
            using var a = Make(1);
            using var b = Make(seed);
            var score = ImageSimilarity.MatchPercent(a, b);
            Assert.True(score < 15, $"seed {seed} scored {score}");
        }
    }
}
