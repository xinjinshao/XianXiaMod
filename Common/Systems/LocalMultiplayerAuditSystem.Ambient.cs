using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;
using XianXia.Common.Players;
using XianXia.Content.Biomes;
using XianXia.Content.Projectiles;
using XianXia.Content.Tiles;

namespace XianXia.Common.Systems;

public sealed partial class LocalMultiplayerAuditSystem
{
    private int warningId, boltId, warningTick, boltTick, startLife;
    private float strikeX;
    private int lightningLoss, biomeTick;
    private bool roof;
    private float roofGap;

    private bool captureWarning, capturedWarning, capturedEdge;
    private float markerY;

    private bool EdgeView => captureWarning && capturedWarning && !capturedEdge && role != null
        && phase == Phase.Ambient && warningId >= 0 && boltId < 0 && wormTicks - warningTick >= 20;

    public override void ModifyScreenPosition()
    {
        if (phase == Phase.Companions && role != null && companionStep is >= RareLampVisualStart and <= RareLampVisualOn)
        {
            Main.screenPosition = RareLampVisualOrigin.ToVector2() * 16
                - new Vector2(Main.screenWidth, Main.screenHeight) * 0.5f;
            return;
        }
        if (!EdgeView) return;
        float zoom = role == "Reader0" ? 1f : 2f;
        Main.screenPosition.Y = markerY - Main.screenHeight * 0.5f * (1f + 1f / zoom) - 540f;
    }

    public override void ModifyTransformMatrix(ref Terraria.Graphics.SpriteViewMatrix transform)
    {
        if (captureWarning && role != null && phase == Phase.Ambient)
            transform.Zoom = new Vector2(role == "Reader0" ? 1f : 2f);
    }

    public override void PostDrawInterface(Microsoft.Xna.Framework.Graphics.SpriteBatch spriteBatch)
    {
        if (phase == Phase.Companions && role != null && companionStep is >= RareLampVisualStart and <= RareLampVisualOn)
        {
            CaptureRareLampFrame(spriteBatch.GraphicsDevice);
            return;
        }
        bool edge = EdgeView;
        // Give scene layers time to redraw after the camera jump.
        if (edge && wormTicks - warningTick < 26) return;
        if (!captureWarning || (capturedWarning && !edge) || role == null || phase != Phase.Ambient
            || warningId < 0 || boltId >= 0 || wormTicks - warningTick < 12 || wormTicks - warningTick > 30) return;
        var device = spriteBatch.GraphicsDevice;
        int width = device.PresentationParameters.BackBufferWidth;
        int height = device.PresentationParameters.BackBufferHeight;
        var pixels = new Color[width * height];
        device.GetBackBufferData(pixels);
        using var frame = new Microsoft.Xna.Framework.Graphics.Texture2D(device, width, height);
        frame.SetData(pixels);
        using var output = System.IO.File.Create(System.IO.Path.Combine(Main.SavePath, edge ? "edge.png" : "warning.png"));
        frame.SaveAsPng(output, width, height);
        if (edge)
        {
            capturedEdge = true;
            var marker = Vector2.Transform(new Vector2(strikeX, markerY) - Main.screenPosition, Main.GameViewMatrix.TransformationMatrix);
            Report($"Loopback edge frame {role} x={(int)marker.X} below={(int)(marker.Y - height)}");
            return;
        }
        capturedWarning = true;
        var point = Vector2.Transform(Main.LocalPlayer.Center - Main.screenPosition, Main.GameViewMatrix.TransformationMatrix);
        float zoom = Main.GameViewMatrix.Zoom.X;
        Report($"Loopback warning frame {role} zoom={zoom:F1} x={(int)(point.X + (strikeX - Main.LocalPlayer.Center.X) * zoom)} y={(int)point.Y}");
    }

    private void CheckAmbient(bool server)
    {
        if (Main.player.Take(2).Any(p => !p.active || p.dead))
        {
            if (wormTicks > 0) FailWipe("ambient participant lost or killed");
            return;
        }
        int x = Main.spawnTileX, y = Main.spawnTileY - 24;
        if (server && wormTicks == 0 && !System.IO.File.Exists(System.IO.Path.Combine(Main.SavePath, "start-ambient.enabled"))) return;
        if (++wormTicks == 1)
        {
            roof = System.IO.File.Exists(System.IO.Path.Combine(Main.SavePath, "roof.enabled"));
            captureWarning = !server && System.IO.File.Exists(System.IO.Path.Combine(Main.SavePath, "visual.enabled"));
            capturedWarning = capturedEdge = false;
            biomeTick = 0;
            roofGap = float.PositiveInfinity;
            if (server)
            {
                for (int i = x - 18; i <= x + 24; i++)
                    for (int j = y - 58; j <= y + 5; j++)
                        Main.tile[i, j].ClearEverything();
                if (roof)
                    for (int i = x - 18; i <= x + 24; i++)
                        Main.tile[i, y - 8].ResetToType(Terraria.ID.TileID.Stone);
                NetMessage.SendTileSquare(-1, x - 18, y - 58, 43, 64);
                // Build the shared biome only in the disposable world, below the strike path.
                for (int i = x - 6; i < x + 6; i++)
                    for (int j = y + 10; j < y + 20; j++)
                        Main.tile[i, j].ResetToType((ushort)ModContent.TileType<ThunderCloudTile>());
                NetMessage.SendTileSquare(-1, x - 6, y + 10, 12, 10);
            }
            else
            {
                // Survive an expert hit without granting immunity or changing the bolt.
                Main.LocalPlayer.ConsumedLifeCrystals = 15;
                Main.LocalPlayer.statLife = startLife = 400;
                lightningLoss = 0;
            }
        }
        var warnings = Main.projectile.Where(p => p.active && p.ModProjectile is TribulationWarningLineProjectile).ToArray();
        var bolts = Main.projectile.Where(p => p.active && p.ModProjectile is TribulationLightningProjectile).ToArray();
        if (warnings.Length > 1 || bolts.Length > 1 || warnings.Length + bolts.Length > 1)
        {
            FailWipe("duplicate ambient strike");
            return;
        }
        if (warnings.Length == 1)
        {
            var warning = warnings[0];
            if (Terraria.ID.ProjectileID.Sets.DrawScreenCheckFluff[warning.type] < 572)
            {
                FailWipe("ambient warning draw distance too short");
                return;
            }
            if (warning.ModProjectile.CanDamage() != false || warning.damage != 30 || warning.ModProjectile is not TribulationWarningLineProjectile { PreviewExtension: 300 } || boltId >= 0
                || warningId >= 0 && (warningId != warning.identity || warning.Center.X != strikeX || wormTicks - warningTick > 40))
            {
                FailWipe($"invalid ambient warning y={warning.Center.Y} damage={warning.damage}");
                return;
            }
            if (warningId < 0)
            {
                warningId = warning.identity;
                warningTick = wormTicks;
                strikeX = warning.Center.X;
                markerY = warning.Center.Y;
                Report($"Loopback ambient warning {role} id={warningId} owner={warning.owner} x={strikeX:F1} life={warning.timeLeft}");
            }
        }
        if (!server)
        {
            Player local = Main.LocalPlayer;
            float targetX = warningId < 0 ? x * 16 : strikeX + (Main.myPlayer == 1 ? 0 : 120);
            local.Center = new Vector2(targetX, y * 16);
            local.velocity = Vector2.Zero;
            local.fallStart = y;
            if (wormTicks == 30 || wormTicks == 1 || wormTicks == warningTick + 1)
                NetMessage.SendData(Terraria.ID.MessageID.PlayerControls, number: Main.myPlayer);
            if (wormTicks == 30) Report($"Loopback ambient ready {role}");
            if (wormTicks < 60) startLife = local.statLife;
            if (local.statLife < startLife && lightningLoss == 0)
            {
                if (boltId < 0 || !local.HasBuff<global::XianXia.Content.Buffs.SpiritualPressureDisorderBuff>())
                {
                    FailWipe($"unexpected damage life={local.statLife} bolt={boltId}");
                    return;
                }
                lightningLoss = startLife - local.statLife;
                Report($"Loopback ambient hit {role} loss={lightningLoss} elapsed={wormTicks - boltTick}");
            }
        }
        bool inBiome = server ? Main.player.Take(2).All(p => p.InModBiome<ThunderMarshCloudsBiome>())
            : Main.LocalPlayer.InModBiome<ThunderMarshCloudsBiome>();
        if (inBiome && biomeTick == 0) biomeTick = wormTicks;
        if (inBiome && ++stable == 30) Report($"Loopback ambient biome {role}");
        if (bolts.Length == 1)
        {
            var bolt = bolts[0];
            if (warningId < 0 || bolt.ModProjectile.CanDamage() != true || bolt.damage != 30
                || System.Math.Abs(bolt.Center.X - strikeX) > 1 || boltId >= 0 && boltId != bolt.identity)
            {
                FailWipe($"invalid bolt {bolt.identity} warning={warningId} damage={bolt.damage} x={bolt.Center.X} valid={bolt.ModProjectile.CanDamage()} elapsed={wormTicks-warningTick}");
                return;
            }
            if (roof)
            {
                roofGap = (y - 8) * 16 - bolt.Bottom.Y;
                if (roofGap < 0 || !WorldGen.SolidTile((int)(strikeX / 16), y - 8))
                {
                    FailWipe($"ambient missing or crossed roof gap={roofGap}");
                    return;
                }
            }
            if (boltId < 0)
            {
                boltId = bolt.identity;
                boltTick = wormTicks;
                Report($"Loopback ambient bolt {role} id={boltId} delay={boltTick - warningTick} y={bolt.Center.Y} target={y*16}");
            }
        }
        if (boltId >= 0 && wormTicks - boltTick == 100)
        {
            int loss = server ? 0 : lightningLoss;
            if (roof)
            {
                if (bolts.Length != 0 || roofGap > (server ? 18 : 54)
                    || !server && Main.LocalPlayer.HasBuff<global::XianXia.Content.Buffs.SpiritualPressureDisorderBuff>())
                {
                    FailWipe($"ambient roof interception failed gap={roofGap}");
                    return;
                }
                Report($"Loopback ambient roof {role} gap={System.Math.Ceiling(roofGap)}");
            }
            if (stable < 30 || (!roof && role == "Reader1" ? loss <= 0 : loss != 0))
            {
                FailWipe($"ambient biome={stable} loss={loss}");
                return;
            }
            Report($"Loopback ambient complete {role} loss={loss}");
            role = null;
        }
        else if (boltId < 0 && (biomeTick == 0 ? wormTicks > 3600 : wormTicks - biomeTick > 600))
            FailWipe($"ambient timeout biome={stable} warning={warningId} bolt={boltId}");
    }
}
