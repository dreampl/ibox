using FluentAssertions;
using JackiVpn.Domain.Visuals;

namespace JackiVpn.UnitTests.Domain;

public sealed class ParticleCheckTests
{
    [Fact]
    public void Check_outline_has_two_continuous_legs_inside_the_icon_box()
    {
        var points=ParticleOutlines.Check(32);
        points.Should().HaveCount(32);
        points.Should().OnlyContain(p=>p.X>=0 && p.X<=1 && p.Y>=0 && p.Y<=1);
        var turn=points.Select((p,i)=>(p,i)).MaxBy(v=>v.p.Y).i;
        turn.Should().BeInRange(1,30);
        points[turn].X.Should().BeInRange(.3,.5);
        points[turn].Y.Should().BeGreaterThan(.65);
        points[^1].X.Should().BeGreaterThan(points[0].X);
        points[^1].Y.Should().BeLessThan(points[0].Y);
        for(var i=1;i<points.Count;i++)
        {
            points[i].X.Should().BeGreaterThan(points[i-1].X);
            Math.Abs(points[i].Y-points[i-1].Y).Should().BeLessThan(.05);
        }
    }

    [Fact]
    public void Completed_morph_stays_on_the_check_when_time_advances()
    {
        var morph=new ParticleMorph(72);var outline=ParticleOutlines.Check(32);morph.SetOutline(outline);
        morph.Compute(0,1,100);var x=morph.X.ToArray();var y=morph.Y.ToArray();
        morph.Compute(15,1,100);
        for(var i=0;i<morph.Count;i++)
        {
            morph.X[i].Should().BeApproximately(x[i],1e-8);
            morph.Y[i].Should().BeApproximately(y[i],1e-8);
            var target=outline[i*outline.Count/morph.Count];
            morph.X[i].Should().BeApproximately(target.X*100,1e-8);
            morph.Y[i].Should().BeApproximately(target.Y*100,1e-8);
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(.3)]
    [InlineData(.7)]
    [InlineData(1)]
    public void Every_morph_stage_has_finite_visible_particles(double progress)
    {
        var morph=new ParticleMorph(72);morph.SetOutline(ParticleOutlines.Check(32));morph.Compute(1.25,progress,96);
        morph.X.Should().OnlyContain(v=>double.IsFinite(v));morph.Y.Should().OnlyContain(v=>double.IsFinite(v));
        morph.Radius.Should().OnlyContain(r=>double.IsFinite(r) && r>0);
        morph.Alpha.Should().OnlyContain(a=>double.IsFinite(a) && a>=0 && a<=1);
    }
}
