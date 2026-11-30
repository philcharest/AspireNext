using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;

namespace AspireNext.Auditor.Similarity;

// Perceptual similarity as a 0-100 "match percent". A 256-bit difference hash (gradient direction on a
// 17x16 grayscale thumbnail) is compared to the candidate's, also mirrored and compared, taking the best.
// Unrelated images differ in ~50% of bits, so that baseline is mapped to 0% (otherwise everything would
// score ~50%): percent = (1 - 2 * hamming / bits) clamped to 0..100. Same-composition crops/resizes/
// recolours land well above 15%. Calibrate the threshold against real data before trusting it blindly.
public static class ImageSimilarity
{
    private const int Size = 16;
    private const int Bits = Size * Size;

    public static ulong[] ComputeHash(Image<Rgba32> image, bool mirror = false)
    {
        using var small = image.Clone(c =>
        {
            c.Resize(Size + 1, Size);
            c.Grayscale();
            if (mirror) c.Flip(FlipMode.Horizontal);
        });

        var hash = new ulong[Bits / 64];
        var bit = 0;
        for (var y = 0; y < Size; y++)
            for (var x = 0; x < Size; x++, bit++)
                if (small[x, y].R < small[x + 1, y].R)
                    hash[bit / 64] |= 1UL << (bit % 64);
        return hash;
    }

    public static double MatchPercent(ulong[] a, ulong[] b)
    {
        var distance = 0;
        for (var i = 0; i < a.Length; i++)
            distance += System.Numerics.BitOperations.PopCount(a[i] ^ b[i]);
        return Math.Clamp((1.0 - 2.0 * distance / Bits) * 100.0, 0, 100);
    }

    public static double MatchPercent(Image<Rgba32> original, Image<Rgba32> candidate)
    {
        var originalHash = ComputeHash(original);
        return Math.Max(
            MatchPercent(originalHash, ComputeHash(candidate)),
            MatchPercent(originalHash, ComputeHash(candidate, mirror: true)));
    }
}
