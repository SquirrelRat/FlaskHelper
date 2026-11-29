using System;
using System.Collections.Generic;
using System.Linq;
using ExileCore;
using ExileCore.PoEMemory.Components;
using ExileCore.PoEMemory.MemoryObjects;
using ExileCore.Shared.Enums;

namespace FlaskHelper;

public static class FlaskInventory
{
    private const string ChargeReductionModName = "flaskchargesused";

    public static List<FlaskView> ReadAll(ExileCore.GameController gameController, FlaskDataFiles data, Action<string> log)
    {
        var flasks = new List<FlaskView>();
        if (data == null || gameController == null)
            return flasks;

        var items = gameController.Game.IngameState.ServerData.PlayerInventories
            .FirstOrDefault(x => x.Inventory?.InventType == InventoryTypeE.Flask)?.Inventory?.InventorySlotItems;

        if (items == null)
            return flasks;

        for (var i = 0; i < items.Count; i++)
        {
            var slotItem = items[i];
            var flask = Read(gameController, slotItem.PosX, slotItem.Item, data, log);
            if (flask.HasValue)
                flasks.Add(flask.Value);
        }

        return flasks;
    }

    private static FlaskView? Read(ExileCore.GameController gameController, int slot, Entity entity, FlaskDataFiles data, Action<string> log)
    {
        if (slot < 0 || slot > 4)
            return null;

        if (entity == null || entity.Address == 0 || string.IsNullOrEmpty(entity.Path))
            return null;

        if (entity.Path.Contains("Tinctures/"))
            return null;

        var baseItem = gameController.Files.BaseItemTypes.Translate(entity.Path);
        if (baseItem == null)
            return null;

        var charges = entity.GetComponent<Charges>();
        var mods = entity.GetComponent<Mods>();
        if (charges == null || mods == null)
            return null;

        var useCharge = CalculateUseCharges(gameController, charges.ChargesPerUse, mods.ItemMods);
        var usesLeft = useCharge > 0 ? charges.NumCharges / useCharge : 0;

        var baseComponent = entity.GetComponent<Base>();
        var baseName = baseComponent?.Name;
        if (string.IsNullOrEmpty(baseName) || !data.Buff1.TryGetValue(baseName, out var buff1))
            return null;

        data.Buff2.TryGetValue(baseName, out var buff2);

        var actions = new HashSet<FlaskActions>();
        if (data.FlaskTypes.TryGetValue(baseItem.BaseName, out var typeAction) && typeAction != FlaskActions.Ignore)
            actions.Add(typeAction);

        var isUnique = mods.ItemRarity == ItemRarity.Unique;
        var instant = FlaskInstantType.None;

        foreach (var mod in mods.ItemMods)
        {
            var name = mod.Name;
            if (name.Contains("instant", StringComparison.OrdinalIgnoreCase))
            {
                if (name.Contains("FlaskPartialInstantRecovery")) instant = FlaskInstantType.Partial;
                else if (name.Contains("FlaskInstantRecoveryOnLowLife")) instant = FlaskInstantType.LowLife;
                else if (name.Contains("FlaskFullInstantRecovery")) instant = FlaskInstantType.Full;
            }

            if (isUnique)
                continue;

            if (name == "FlaskEffectNotRemovedOnFullMana")
                buff2 = "flask_effect_mana_not_removed_when_full";

            if (data.FlaskMods.TryGetValue(name, out var modAction) && modAction != FlaskActions.Ignore)
                actions.Add(modAction);
        }

        if (isUnique && data.UniqueFlaskNames.TryGetValue(mods.UniqueName, out var uniqueAction)
            && uniqueAction != FlaskActions.Ignore)
            actions.Add(uniqueAction);

        return new FlaskView
        {
            Slot = slot,
            BaseName = baseItem.BaseName,
            Actions = actions,
            InstantType = instant,
            UsesLeft = usesLeft,
            Buff1 = buff1,
            Buff2 = buff2 ?? ""
        };
    }

    private static int CalculateUseCharges(ExileCore.GameController gameController, float baseUseCharges, List<ItemMod> flaskMods)
    {
        var playerStats = gameController.EntityListWrapper.Player?.GetComponent<Stats>();
        if (playerStats == null || !playerStats.StatDictionary.TryGetValue(GameStat.FlaskChargesUsedPct, out var statReduction))
            statReduction = 0;

        var totalReduction = statReduction;
        if (flaskMods != null)
        {
            foreach (var mod in flaskMods)
            {
                if (mod.Name.Contains(ChargeReductionModName, StringComparison.OrdinalIgnoreCase) && mod.Values.Count > 0)
                    totalReduction += (int)mod.Values[0];
            }
        }

        if (totalReduction != 0)
            baseUseCharges = (100 + totalReduction) / 100f * baseUseCharges;

        return (int)Math.Floor(baseUseCharges);
    }
}
