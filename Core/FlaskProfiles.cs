using System.Collections.Generic;

namespace FlaskHelper;

/// <summary>
/// Everything about how one kind of flask is used. Keyed by the flask's base name, so a different
/// flask of the same type in the bar inherits the same profile.
/// </summary>
public sealed class FlaskProfile
{
    public int ReservedUses { get; set; }
    public bool BossMode { get; set; }
    public List<TriggerInstance> Rows { get; set; } = new();

    /// <summary>
    /// Rows the user deleted. Without this the seeding pass would put a seeded row straight back
    /// the next time it ran, which made ailments impossible to remove.
    /// </summary>
    public List<TriggerKind> RemovedRows { get; set; } = new();
}

public static class FlaskProfiles
{
    public static readonly TriggerKind[] AilmentKinds =
    {
        TriggerKind.Frozen, TriggerKind.Burning, TriggerKind.Shocked, TriggerKind.Cursed,
        TriggerKind.Poisoned, TriggerKind.Bleeding, TriggerKind.CorruptingBlood
    };

    public static bool IsAilment(TriggerKind kind) => System.Array.IndexOf(AilmentKinds, kind) >= 0;

    /// <summary>Rows the card offers. Anything not listed here is not shown, and cannot fire.</summary>
    public static bool OffersAilments(FlaskView flask) => true;

    public static bool OffersLife(FlaskView flask)
        => flask.HasAction(FlaskActions.Life) || flask.HasAction(FlaskActions.Hybrid);

    public static bool OffersMana(FlaskView flask) => flask.HasAction(FlaskActions.Mana);

    public static bool OffersMonsters(FlaskView flask)
        => flask.HasAction(FlaskActions.Defense)
           || flask.HasAction(FlaskActions.Offense)
           || flask.HasAction(FlaskActions.OffenseAndSpeedrun);

    public static bool OffersMovement(FlaskView flask) => flask.HasAction(FlaskActions.Speedrun);

    public static string Key(FlaskView flask) => flask.BaseName ?? "";

    /// <summary>Writes the rows a person would write for this flask, from what the flask actually does.</summary>
    public static FlaskProfile Create(FlaskView flask)
    {
        var profile = new FlaskProfile();

        if (OffersLife(flask))
            profile.Rows.Add(new TriggerInstance { Kind = TriggerKind.LowLife, Percent = flask.Instant ? 50 : 65 });

        if (OffersMana(flask))
        {
            profile.Rows.Add(new TriggerInstance { Kind = TriggerKind.LowMana, Percent = flask.Instant ? 10 : 30 });
            if (!flask.Instant)
                profile.Rows.Add(new TriggerInstance { Kind = TriggerKind.ManaBelowFlat, FlatValue = 10 });
        }

        if (flask.HasAction(FlaskActions.BleedImmune))
        {
            profile.Rows.Add(new TriggerInstance { Kind = TriggerKind.Bleeding });
            profile.Rows.Add(new TriggerInstance { Kind = TriggerKind.CorruptingBlood, MinStacks = 10 });
        }

        if (flask.HasAction(FlaskActions.FreezeImmune))
            profile.Rows.Add(new TriggerInstance { Kind = TriggerKind.Frozen });

        if (flask.HasAction(FlaskActions.IgniteImmune))
            profile.Rows.Add(new TriggerInstance { Kind = TriggerKind.Burning });

        if (flask.HasAction(FlaskActions.ShockImmune))
            profile.Rows.Add(new TriggerInstance { Kind = TriggerKind.Shocked });

        if (flask.HasAction(FlaskActions.PoisonImmune))
            profile.Rows.Add(new TriggerInstance { Kind = TriggerKind.Poisoned });

        if (flask.HasAction(FlaskActions.CurseImmune))
            profile.Rows.Add(new TriggerInstance { Kind = TriggerKind.Cursed });

        if (OffersMonsters(flask))
            profile.Rows.Add(new TriggerInstance { Kind = TriggerKind.MonstersNearby, Count = 3, Distance = 400 });

        if (OffersMovement(flask))
            profile.Rows.Add(new TriggerInstance { Kind = TriggerKind.MovingFor, Ms = 1500, Enabled = false });

        return profile;
    }

    /// <summary>Writes the rows a flask of this type should have, without touching rows that exist.</summary>
    public static void EnsureRows(FlaskProfile profile, FlaskView flask)
    {
        if (profile == null)
            return;

        profile.Rows ??= new List<TriggerInstance>();
        var seeded = Create(flask);

        foreach (var row in seeded.Rows)
        {
            if (FindRow(profile, row.Kind) != null)
                continue;

            if (profile.RemovedRows != null && profile.RemovedRows.Contains(row.Kind))
                continue;

            profile.Rows.Add(row);
        }
    }

    public static TriggerInstance FindRow(FlaskProfile profile, TriggerKind kind)
    {
        if (profile?.Rows == null)
            return null;

        foreach (var row in profile.Rows)
        {
            if (row != null && row.Kind == kind)
                return row;
        }

        return null;
    }

    public static void AddOrReplace(FlaskProfile profile, TriggerInstance row)
    {
        if (profile?.Rows == null || row == null)
            return;

        // Re-adding a row the user deleted clears the tombstone, or seeding would fight the user.
        profile.RemovedRows?.RemoveAll(kind => kind == row.Kind);

        for (var i = 0; i < profile.Rows.Count; i++)
        {
            if (profile.Rows[i] != null && profile.Rows[i].Kind == row.Kind)
            {
                profile.Rows[i] = row;
                return;
            }
        }

        profile.Rows.Add(row);
    }

    public static void Remove(FlaskProfile profile, TriggerKind kind)
    {
        if (profile?.Rows == null)
            return;

        profile.Rows.RemoveAll(row => row == null || row.Kind == kind);

        profile.RemovedRows ??= new List<TriggerKind>();
        if (!profile.RemovedRows.Contains(kind))
            profile.RemovedRows.Add(kind);
    }

    public static List<TriggerInstance> EnabledRows(FlaskProfile profile)
    {
        var enabled = new List<TriggerInstance>();
        if (profile?.Rows == null)
            return enabled;

        foreach (var row in profile.Rows)
        {
            if (row != null && row.Enabled)
                enabled.Add(row);
        }

        return enabled;
    }

    /// <summary>A fresh row for a kind, with the numbers that kind expects.</summary>
    public static TriggerInstance NewRow(TriggerKind kind)
    {
        switch (kind)
        {
            case TriggerKind.LowLife:
            case TriggerKind.LowEnergyShield:
            case TriggerKind.LowMana:
                return new TriggerInstance { Kind = kind, Percent = 50 };
            case TriggerKind.ManaBelowFlat:
                return new TriggerInstance { Kind = kind, FlatValue = 10 };
            case TriggerKind.CorruptingBlood:
                return new TriggerInstance { Kind = kind, MinStacks = 10 };
            case TriggerKind.MonstersNearby:
                return new TriggerInstance { Kind = kind, Count = 3, Distance = 400 };
            case TriggerKind.MovingFor:
                return new TriggerInstance { Kind = kind, Ms = 1500 };
            default:
                return new TriggerInstance { Kind = kind };
        }
    }
}

