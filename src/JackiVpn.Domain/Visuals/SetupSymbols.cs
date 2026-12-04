namespace JackiVpn.Domain.Visuals;

public enum SetupSymbol { Brand, Telegram, Link, Sync, Smart, Later, Back, Servers, Check, Light, Dark, Display, Language, Forward }

public static class SetupSymbols
{
    public const int StrokeCount = 12;
    public const int SamplesPerStroke = 32;
    public const int Samples = StrokeCount * SamplesPerStroke;
    public static string CompactLabel(string label) => label switch
    {
        "Continue without Telegram" => "Use my own link",
        "Sync with another device" => "Sync device",
        "Use existing or synced servers" or "Use existing servers" => "Saved servers",
        "Back to Telegram sign-in" => "Back to sign-in",
        "Use the IBOX bot instead" => "Use Telegram bot",
        "استفاده از سرورهای موجود یا همگام‌شده" => "سرورهای موجود",
        "همگام‌سازی با دستگاه دیگر" => "همگام‌سازی",
        "ادامه بدون تلگرام" => "ورود لینک شخصی",
        _ => label,
    };
    public static SetupSymbol ForLabel(string label)
    {
        if (label is "Dark" or "تاریک") { return SetupSymbol.Dark; }
        if (label is "Light" or "روشن") { return SetupSymbol.Light; }
        if (label is "Follow system" or "System" or "سیستم") { return SetupSymbol.Display; }
        if (label is "فارسی" or "English" or "System language" or "زبان سیستم") { return SetupSymbol.Language; }
        if (label is "Continue" or "ادامه") { return SetupSymbol.Forward; }
        if (label.Contains("without", StringComparison.OrdinalIgnoreCase) || label.Contains("بدون", StringComparison.Ordinal)) { return SetupSymbol.Link; }
        if (label.Contains("Telegram", StringComparison.OrdinalIgnoreCase) || label.Contains("تلگرام", StringComparison.Ordinal)) { return SetupSymbol.Telegram; }
        if (label.Contains("Sync", StringComparison.OrdinalIgnoreCase) || label.Contains("همگام", StringComparison.Ordinal)) { return SetupSymbol.Sync; }
        if (label.Contains("Smart", StringComparison.OrdinalIgnoreCase) || label.Contains("هوشمند", StringComparison.Ordinal)) { return SetupSymbol.Smart; }
        if (label.Contains("later", StringComparison.OrdinalIgnoreCase) || label.Contains("بعداً", StringComparison.Ordinal)) { return SetupSymbol.Later; }
        if (label.Contains("Back", StringComparison.OrdinalIgnoreCase) || label.Contains("بازگشت", StringComparison.Ordinal)) { return SetupSymbol.Back; }
        if (label.Contains("server", StringComparison.OrdinalIgnoreCase) || label.Contains("سرور", StringComparison.Ordinal)) { return SetupSymbol.Servers; }
        return SetupSymbol.Link;
    }
    public static (double X, double Y)[] Points(SetupSymbol symbol)
    {
        (double X, double Y)[][] strokes = symbol switch
        {
            SetupSymbol.Brand => [[(5,5),(5,19)],[(10,5),(10,19)],[(15,5),(15,19)],[(20,5),(20,19)]],
            SetupSymbol.Telegram => [Round([(3,10),(21,3),(17,21),(11,15),(7,18),(8,12),(3,10)]),[(8,12),(17,6),(11,15)]],
            SetupSymbol.Link => [Round([(10,8),(13,5),(17,5),(19,7),(19,11),(15,15)]),Round([(14,16),(11,19),(7,19),(5,17),(5,13),(9,9)]),[(9,15),(15,9)]],
            SetupSymbol.Sync => [Arc(12,12,8,210,355),Arc(12,12,8,30,175),Round([(17,8),(20,12),(22,7)]),Round([(7,16),(4,12),(2,17)])],
            SetupSymbol.Smart => [Round([(13,3),(5,13),(11,13),(10,21),(19,10),(13,10),(13,3)])],
            SetupSymbol.Later => [Arc(12,12,9,-90,270),Round([(12,7),(12,12),(16,14)])],
            SetupSymbol.Back => [Round([(15,5),(8,12),(15,19)]),[(8,12),(21,12)]],
            SetupSymbol.Forward => [Round([(9,5),(16,12),(9,19)]),[(3,12),(16,12)]],
            SetupSymbol.Servers => [Round([(4,4),(20,4),(20,10),(4,10),(4,4)]),Round([(4,14),(20,14),(20,20),(4,20),(4,14)]),[(7,7),(9,7)],[(7,17),(9,17)]],
            SetupSymbol.Display => [Round([(3,4),(21,4),(21,17),(3,17),(3,4)]),[(12,17),(12,21)],[(8,21),(16,21)]],
            SetupSymbol.Language => [[(3,5),(14,5)],[(8,3),(8,5)],Round([(5,8),(8,12),(13,15)]),Round([(12,5),(10,10),(7,13),(3,15)]),Round([(12,21),(17,10),(22,21)]),[(14,17),(20,17)]],
            SetupSymbol.Check => [Round([(4,12),(10,18),(21,5)])],
            SetupSymbol.Dark => [Round(Arc(12,12,9,-65,245).Concat(Arc(16,8,8,135,290)).ToArray())],
            SetupSymbol.Light => [Arc(12,12,4.5,-90,270),[(12,2),(12,4)],[(12,20),(12,22)],[(2,12),(4,12)],[(20,12),(22,12)],[(5,5),(6.5,6.5)],[(17.5,17.5),(19,19)],[(5,19),(6.5,17.5)],[(17.5,6.5),(19,5)]],
            _ => throw new ArgumentOutOfRangeException(nameof(symbol)),
        };
        var result = new (double X, double Y)[Samples];
        for (var stroke = 0; stroke < StrokeCount; stroke++)
        {
            var path = stroke < strokes.Length ? strokes[stroke] : [(12d,12d),(12d,12d)];
            var lengths = new double[path.Length];
            for (var i=1;i<path.Length;i++) { lengths[i]=lengths[i-1]+Math.Sqrt(Math.Pow(path[i].X-path[i-1].X,2)+Math.Pow(path[i].Y-path[i-1].Y,2)); }
            var segment=1;
            for (var i=0;i<SamplesPerStroke;i++)
            {
                var distance=lengths[^1]*i/(SamplesPerStroke-1);
                while (segment<path.Length-1 && lengths[segment]<distance) { segment++; }
                var t=(distance-lengths[segment-1])/Math.Max(0.000001,lengths[segment]-lengths[segment-1]);
                result[stroke*SamplesPerStroke+i]=(path[segment-1].X+(path[segment].X-path[segment-1].X)*t,path[segment-1].Y+(path[segment].Y-path[segment-1].Y)*t);
            }
        }
        return result;
    }
    public static bool VisibleStroke((double X,double Y)[] from, (double X,double Y)[] to, double progress, int stroke)
    {
        var start=stroke*SamplesPerStroke;
        var x=from[start].X+(to[start].X-from[start].X)*progress;
        var y=from[start].Y+(to[start].Y-from[start].Y)*progress;
        for(var i=start+1;i<start+SamplesPerStroke;i++)
        {
            var dx=from[i].X+(to[i].X-from[i].X)*progress-x;
            var dy=from[i].Y+(to[i].Y-from[i].Y)*progress-y;
            if(dx*dx+dy*dy>0.0025) { return true; }
        }
        return false;
    }
    private static (double X,double Y)[] Arc(double x,double y,double radius,double start,double end)
        => Enumerable.Range(0,97).Select(i => { var a=(start+(end-start)*i/96)*Math.PI/180; return (x+radius*Math.Cos(a),y+radius*Math.Sin(a)); }).ToArray();

    private static (double X,double Y)[] Round((double X,double Y)[] path)
    {
        var points=new List<(double X,double Y)> { path[0] };
        for(var i=1;i<path.Length-1;i++)
        {
            var a=path[i-1];var b=path[i];var c=path[i+1];
            var entry=(X:b.X+(a.X-b.X)*0.12,Y:b.Y+(a.Y-b.Y)*0.12);
            var exit=(X:b.X+(c.X-b.X)*0.12,Y:b.Y+(c.Y-b.Y)*0.12);
            points.Add(entry);
            for(var j=1;j<=8;j++) { var t=j/8d;var u=1-t;points.Add((u*u*entry.X+2*u*t*b.X+t*t*exit.X,u*u*entry.Y+2*u*t*b.Y+t*t*exit.Y)); }
        }
        points.Add(path[^1]);return points.ToArray();
    }
}
