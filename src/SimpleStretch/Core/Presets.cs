namespace SimpleStretch.Core;

public sealed record Preset(int Width, int Height, string Aspect, bool Popular = false)
{
    public string Text => $"{Width} x {Height}";
}

public static class Presets
{
    private static readonly Preset[] All =
    {
        new(1440, 1080, "4:3",  Popular: true),
        new(1280,  960, "4:3",  Popular: true),
        new(1024,  768, "4:3",  Popular: true),
        new(1280, 1024, "5:4",  Popular: true),
        new(1152,  864, "4:3"),
        new(1600, 1200, "4:3"),
        new(1920, 1440, "4:3"),
        new( 800,  600, "4:3"),
        new( 640,  480, "4:3"),
        new(1680, 1050, "16:10"),
        new(1440,  900, "16:10"),
        new(1280,  800, "16:10"),
        new(1920, 1200, "16:10"),
        new(1600,  900, "16:9"),
        new(1280,  720, "16:9"),
    };

    public static List<Preset> For(int nativeWidth, int nativeHeight)
    {
        var fitting = All
            .Where(p => p.Width <= nativeWidth && p.Height <= nativeHeight)
            .ToList();

        double nativeAspect = (double)nativeWidth / nativeHeight;
        var stretching = fitting
            .Where(p => Math.Abs((double)p.Width / p.Height - nativeAspect) > 0.01)
            .ToList();

        if (stretching.Count >= 3) fitting = stretching;

        int maxFourThree = nativeHeight - (nativeHeight % 3);
        int w = maxFourThree * 4 / 3;
        if (w <= nativeWidth && !fitting.Any(p => p.Width == w && p.Height == maxFourThree))
            fitting.Insert(0, new Preset(w, maxFourThree, "4:3", Popular: true));

        return fitting
            .OrderByDescending(p => p.Popular)
            .ThenByDescending(p => (long)p.Width * p.Height)
            .ToList();
    }

    public static string DescribeAspect(int w, int h)
    {
        int g = Gcd(w, h);
        int aw = w / g, ah = h / g;

        if (aw > 32 || ah > 32) return $"{(double)w / h:0.00}:1";
        return $"{aw}:{ah}";
    }

    private static int Gcd(int a, int b) => b == 0 ? a : Gcd(b, a % b);
}
