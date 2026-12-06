using System;
using System.Linq;
using Terraria;
using Terraria.Localization;
using Terraria.ModLoader;
using XianXia.Content.Projectiles;

namespace XianXia.Common.Systems;

public partial class SummonAuditSystem
{
    private static void AuditProjectileNames(Action<bool, string> check)
    {
        var mod = ModContent.GetInstance<SpiritBolt>().Mod;
        var projectiles = mod.GetContent<ModProjectile>().ToArray();
        check(projectiles.Length == 46, $"native projectile name audit covers 46 registered types, found {projectiles.Length}");

        var previousCulture = Language.ActiveCulture;
        try
        {
            foreach (var culture in new[] { GameCulture.CultureName.English, GameCulture.CultureName.Chinese })
            {
                LanguageManager.Instance.SetLanguage(GameCulture.FromCultureName(culture));
                bool chinese = culture == GameCulture.CultureName.Chinese;
                foreach (var projectile in projectiles)
                {
                    var name = Lang.GetProjectileName(projectile.Type);
                    check(name.Key == $"Mods.{mod.Name}.Projectiles.{projectile.Name}.DisplayName" &&
                        !string.IsNullOrWhiteSpace(name.Value) && !name.Value.Contains(name.Key) &&
                        (chinese ? name.Value.Any(c => c >= '\u4e00' && c <= '\u9fff') : !name.Value.Contains("Projectile")),
                        $"native projectile {projectile.Name} resolves its {culture} display name ({name.Value})");
                }

                string split = Lang.GetProjectileName(ModContent.ProjectileType<SpiritBolt>()).Value;
                string crossbow = Lang.GetProjectileName(ModContent.ProjectileType<SpiritBoltProjectile>()).Value;
                check(split == (chinese ? "分裂灵矢" : "Split Spirit Bolt") &&
                    crossbow == (chinese ? "灵气弹" : "Spirit Bolt"),
                    $"native {culture} names distinguish the split bolt from the crossbow bolt");
            }
        }
        finally
        {
            LanguageManager.Instance.SetLanguage(previousCulture);
        }
    }
}
