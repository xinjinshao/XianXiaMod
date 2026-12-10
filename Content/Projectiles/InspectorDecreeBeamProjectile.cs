using Microsoft.Xna.Framework;
using XianXia.Common.Projectiles;
namespace XianXia.Content.Projectiles;
public class InspectorDecreeBeamProjectile : HostileJudgmentBeamProjectile
{
    internal const int ColumnWidth = 64, ColumnHeight = 480, AnchorSize = 32;
    public override string Texture => "XianXia/Content/Projectiles/SpiritBolt";
    protected override int BeamWidth => ColumnWidth;
    protected override int BeamHeight => ColumnHeight;
    protected override int PhysicalWidth => AnchorSize;
    protected override int PhysicalHeight => AnchorSize;
    protected override Color BeamColor => Color.OrangeRed;
}
