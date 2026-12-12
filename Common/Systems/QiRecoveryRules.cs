namespace XianXia.Common.Systems;
public static class QiRecoveryRules
{
    public const int BaseRecovery = 40, PressureCost = 10, CooldownTicks = 1800;
    internal enum Blocker { None, Undiscovered, InvalidPool, Full, Fatigue }

    public static bool CanUse(bool awakened, int energy, int maximum, bool coolingDown) =>
        UseBlocker(awakened, energy, maximum, coolingDown) == Blocker.None;

    internal static Blocker UseBlocker(bool awakened, int energy, int maximum, bool coolingDown)
    {
        if (!awakened) return Blocker.Undiscovered;
        if (maximum <= 0 || energy < 0) return Blocker.InvalidPool;
        if (energy >= maximum) return Blocker.Full;
        return coolingDown ? Blocker.Fatigue : Blocker.None;
    }
}
