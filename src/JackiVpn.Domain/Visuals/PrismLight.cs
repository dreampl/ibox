namespace JackiVpn.Domain.Visuals;

public static class PrismLight
{
    public static readonly uint[] Spectrum = [0xFF4F7CFF,0xFF6BCBFF,0xFF94E7DA,0xFFF5DB9A,0xFFF0A8C5,0xFFBAA5EF,0xFF6C9AFF];
    public static double Height(double x,int band,double time,double focus) =>
        .65+band*.045+.055*Math.Sin(x*5.4+time*.32+band*.55)-.12*Math.Exp(-Math.Pow((x-focus)*2.3,2))+.02*Math.Cos(x*8-time*.23);
}
