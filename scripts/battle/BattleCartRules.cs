using System;
using ThreeKingdom.Data;
using static ThreeKingdom.Battle.BattleUnitTypes;

namespace ThreeKingdom.Battle;

internal static class BattleCartRules
{
    internal static readonly SupplyCartStock Standard = new(1, 30, 10, 3000, 2000);
    // Reserved for a future unlock. Only Lv.1 may deploy in this phase.
    internal static readonly SupplyCartStock Advanced = new(2, 50, 18, 6000, 4000);

    internal static SupplyCartStock? Restore(string troop, SupplyCartStock? saved)
    {
        if (troop != TroopSupplyCart) return null;
        if (saved == null) return Standard;
        return new(1, Math.Clamp(saved.Arrows, 0, Standard.Arrows),
            Math.Clamp(saved.Stones, 0, Standard.Stones),
            Math.Clamp(saved.Medicine, 0, Standard.Medicine),
            Math.Clamp(saved.Parts, 0, Standard.Parts));
    }

    internal static int Available(this SupplyCartStock stock, string troop) => troop switch
    {
        TroopArcher or TroopCrossbow => stock.Arrows,
        TroopCatapult => stock.Stones,
        _ => 0
    };

    internal static bool NeedsAiAmmo(this SupplyCartStock stock, string troop, int? ammo) =>
        ammo.HasValue && stock.Available(troop) > 0 && ammo.Value <= (troop switch
        {
            TroopArcher => 4,
            TroopCrossbow => 3,
            TroopCatapult => 2,
            _ => -1
        });

    internal static SupplyCartStock SpendAmmo(this SupplyCartStock stock, string troop, int amount)
    {
        if (amount < 0 || amount > stock.Available(troop))
            throw new ArgumentOutOfRangeException(nameof(amount));
        return troop == TroopCatapult ? stock with { Stones = stock.Stones - amount }
            : stock with { Arrows = stock.Arrows - amount };
    }
}
