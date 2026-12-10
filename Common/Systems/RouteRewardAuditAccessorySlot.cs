using System;
using Terraria;
using Terraria.ModLoader;

namespace XianXia.Common.Systems;

internal sealed class RouteRewardAuditAccessorySlot : ModAccessorySlot
{
    internal bool Enabled { get; set; } = true;

    public override bool IsLoadingEnabled(Mod mod) =>
        Main.dedServ && Environment.GetEnvironmentVariable("XIANXIA_AUDIT_SUMMONS") == "1";

    public override bool IsEnabled() => Enabled;
}
