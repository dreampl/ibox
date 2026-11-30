namespace JackiVpn.Domain.Visuals;

public enum SetupSymbol { Brand, Telegram, Link, Sync, Smart, Later, Back, Servers, Check, Light, Dark, Display, Language, Forward }

public static class SetupSymbols
{
    public const int Samples = 160;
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
        (double X, double Y)[] path = symbol switch
        {
            SetupSymbol.Telegram => [(3,11),(22,3),(17,22),(10,16),(8,20),(9,13),(18,6),(10,16),(3,11)],
            SetupSymbol.Link => [(10,8),(13,5),(17,4),(20,6),(20,10),(15,15),(11,15),(9,13),(10,10),(14,9),(16,11),(15,15),(10,20),(6,20),(4,18),(4,14),(7,11)],
            SetupSymbol.Sync => [(5,8),(8,5),(13,4),(18,6),(21,10),(16,10),(21,10),(21,5),(21,10),(19,16),(15,20),(10,20),(5,17),(3,13),(8,13),(3,13),(3,18)],
            SetupSymbol.Smart => [(4,18),(9,18),(9,7),(18,7),(15,4),(18,7),(15,10),(18,7),(9,7),(9,18),(18,18),(15,15),(18,18),(15,21)],
            SetupSymbol.Later => [(12,3),(18,5),(21,10),(20,16),(16,20),(10,21),(5,18),(3,12),(5,6),(12,3),(12,12),(17,15)],
            SetupSymbol.Back => [(17,4),(8,12),(17,20),(8,12),(22,12)],
            SetupSymbol.Servers => [(4,4),(20,4),(20,11),(4,11),(4,4),(7,7),(7,8),(4,11),(4,20),(20,20),(20,13),(4,13),(7,16),(7,17)],
            SetupSymbol.Display => [(3,4),(21,4),(21,17),(3,17),(3,4),(3,17),(12,17),(12,21),(7,21),(17,21)],
            SetupSymbol.Language => [(4,5),(14,5),(14,7),(10,13),(4,17),(10,13),(14,17),(10,13),(6,8),(10,13),(17,8),(22,21),(20,16),(14,16),(12,21)],
            SetupSymbol.Forward => [(4,12),(21,12),(14,5),(21,12),(14,19)],
            SetupSymbol.Check => [(4,12),(10,18),(21,5)],
            _ => [(5,5),(5,19),(10,19),(10,5),(15,5),(15,19),(20,19),(20,5)],
        };
        if (symbol == SetupSymbol.Dark)
        {
            path = Arc(12,12,9,-70,240,100).Concat(Arc(16,8,8,140,290,60)).ToArray();
        }
        else if (symbol == SetupSymbol.Light) { path = Arc(12,12,6,-90,270,100).Concat(new (double,double)[] { (12,6),(12,2),(12,6),(12,18),(12,22),(12,18),(6,12),(2,12),(6,12),(18,12),(22,12) }).ToArray(); }
        else if (symbol == SetupSymbol.Later)
        {
            path = Arc(12,12,9,-90,270,128).Concat(new (double,double)[] { (12,12),(17,15) }).ToArray();
        }
        else if (symbol == SetupSymbol.Sync)
        {
            path = Arc(12,12,8.5,210,520,112).Concat(new (double,double)[] { (18.5,6),(20,10),(15.5,10) }).ToArray();
        }
        else if (symbol == SetupSymbol.Link) { path = Smooth(path); }
        var lengths = new double[path.Length];
        for (var i=1; i<path.Length; i++) { lengths[i] = lengths[i-1] + Math.Sqrt(Math.Pow(path[i].X-path[i-1].X,2)+Math.Pow(path[i].Y-path[i-1].Y,2)); }
        var points = new (double X,double Y)[Samples];
        for (var i=0; i<Samples; i++)
        {
            var distance = lengths[^1] * i / (Samples-1); var segment=1;
            while (segment<lengths.Length-1 && lengths[segment]<distance) { segment++; }
            var t=(distance-lengths[segment-1])/Math.Max(0.0001,lengths[segment]-lengths[segment-1]);
            points[i]=(path[segment-1].X+(path[segment].X-path[segment-1].X)*t,path[segment-1].Y+(path[segment].Y-path[segment-1].Y)*t);
        }
        return points;
    }
    private static IEnumerable<(double X,double Y)> Arc(double x,double y,double radius,double start,double end,int count)
    {
        for(var i=0;i<=count;i++) { var angle=(start+(end-start)*i/count)*Math.PI/180; yield return (x+radius*Math.Cos(angle),y+radius*Math.Sin(angle)); }
    }
    private static (double X,double Y)[] Smooth((double X,double Y)[] path)
    {
        var result=new List<(double,double)>();
        for(var i=0;i<path.Length-1;i++)
        {
            var a=path[Math.Max(0,i-1)]; var b=path[i]; var c=path[i+1]; var d=path[Math.Min(path.Length-1,i+2)];
            for(var sample=0;sample<12;sample++)
            {
                var t=sample/12d; var t2=t*t; var t3=t2*t;
                double Coordinate(double p0,double p1,double p2,double p3)=>Math.Clamp(0.5*((2*p1)+(-p0+p2)*t+(2*p0-5*p1+4*p2-p3)*t2+(-p0+3*p1-3*p2+p3)*t3),0,24);
                result.Add((Coordinate(a.X,b.X,c.X,d.X),Coordinate(a.Y,b.Y,c.Y,d.Y)));
            }
        }
        result.Add(path[^1]); return result.ToArray();
    }
}
