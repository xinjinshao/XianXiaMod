using Microsoft.Xna.Framework;
using XianXia.Common.Projectiles;
namespace XianXia.Content.Projectiles;

public class CoreSeveranceBladeProjectile : HostileJudgmentBeamProjectile
{
    internal const int BladeWidth = 480, BladeHeight = 32, AnchorSize = 32;
    public override string Texture => "XianXia/Content/Projectiles/SpiritBolt";
    protected override int BeamWidth => BladeWidth;
    protected override int BeamHeight => BladeHeight;
    protected override int PhysicalWidth => AnchorSize;
    protected override int PhysicalHeight => AnchorSize;
    protected override Color BeamColor => Color.OrangeRed;
}
