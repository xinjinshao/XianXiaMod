using XianXia.Common.Projectiles;
namespace XianXia.Content.Projectiles;
public class TabletJudgmentBeamProjectile : HostileJudgmentBeamProjectile
{
    internal const int ColumnWidth = 32, ColumnHeight = 480, AnchorSize = 32;
    protected override int BeamWidth => ColumnWidth;
    protected override int BeamHeight => ColumnHeight;
    protected override int PhysicalWidth => AnchorSize;
    protected override int PhysicalHeight => AnchorSize;
    public override string Texture => "XianXia/Content/Projectiles/SpiritBolt";
}
