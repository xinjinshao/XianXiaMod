using System;

namespace XianXia.Common.Systems;

public static class SpiritHerbRules
{
    public const int FrameWidth = 18;
    public const int MatureStage = 2;
    public const int MatureRoots = 1, SeedMin = 1, MatureSeedMax = 3;
    public static int Stage(int frameX) => Math.Clamp(frameX / FrameWidth, 0, MatureStage);
    public static short NextFrame(int frameX) => (short)(Math.Min(MatureStage, Stage(frameX) + 1) * FrameWidth);
    public static int RootYield(int frameX) => Stage(frameX) == MatureStage ? MatureRoots : 0;
    public static int SeedYield(int frameX, int roll) => Stage(frameX) == MatureStage
        ? SeedMin + Math.Clamp(roll, 0, MatureSeedMax - SeedMin) : SeedMin;
    public static float DrawScale(int frameX) => Stage(frameX) switch { 0 => 0.4f, 1 => 0.7f, _ => 1f };
}
