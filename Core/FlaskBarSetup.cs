using System.Collections.Generic;

namespace FlaskHelper;

/// <summary>
/// Reads a flask as it sits in the bar and writes the conditions a person would have written for it.
/// This is what makes the plugin work before anything is configured.
/// </summary>
public static class FlaskBarSetup
{
    public sealed class Setup
    {
        public bool Enabled { get; init; }
        public bool MatchAny { get; init; }
        public List<TriggerInstance> Conditions { get; init; } = new();
    }

    public static Setup ForFlask(FlaskView flask)
    {
        var conditions = new List<TriggerInstance>();
        var instant = flask.Instant;

        if (flask.HasAction(FlaskActions.Life) || flask.HasAction(FlaskActions.Hybrid))
            conditions.Add(new TriggerInstance { Kind = TriggerKind.LowLife, Percent = instant ? 50 : 65 });

        if (flask.HasAction(FlaskActions.Mana) && !flask.HasAction(FlaskActions.Hybrid))
        {
            conditions.Add(new TriggerInstance { Kind = TriggerKind.LowMana, Percent = instant ? 10 : 30 });
            if (!instant)
                conditions.Add(new TriggerInstance { Kind = TriggerKind.ManaBelowFlat, FlatValue = 10 });
        }

        if (flask.HasAction(FlaskActions.BleedImmune))
        {
            conditions.Add(new TriggerInstance { Kind = TriggerKind.Bleeding });
            conditions.Add(new TriggerInstance { Kind = TriggerKind.CorruptingBlood, MinStacks = 10 });
        }

        if (flask.HasAction(FlaskActions.FreezeImmune))
            conditions.Add(new TriggerInstance { Kind = TriggerKind.Frozen });

        if (flask.HasAction(FlaskActions.IgniteImmune))
            conditions.Add(new TriggerInstance { Kind = TriggerKind.Burning });

        if (flask.HasAction(FlaskActions.ShockImmune))
            conditions.Add(new TriggerInstance { Kind = TriggerKind.Shocked });

        if (flask.HasAction(FlaskActions.PoisonImmune))
            conditions.Add(new TriggerInstance { Kind = TriggerKind.Poisoned });

        if (flask.HasAction(FlaskActions.CurseImmune))
            conditions.Add(new TriggerInstance { Kind = TriggerKind.Cursed });

        if (flask.HasAction(FlaskActions.Defense))
        {
            conditions.Add(new TriggerInstance { Kind = TriggerKind.LowLife, Percent = 50 });
            conditions.Add(new TriggerInstance { Kind = TriggerKind.LowEnergyShield, Percent = 50 });
            conditions.Add(new TriggerInstance { Kind = TriggerKind.MonstersNearby, Count = 3, Distance = 400 });
        }

        if (flask.HasAction(FlaskActions.Speedrun))
            conditions.Add(new TriggerInstance { Kind = TriggerKind.MovingFor, Ms = 1500 });

        if (flask.HasAction(FlaskActions.Offense) || flask.HasAction(FlaskActions.OffenseAndSpeedrun))
            conditions.Add(new TriggerInstance { Kind = TriggerKind.MonstersNearby, Count = 3, Distance = 400 });

        return new Setup
        {
            Enabled = conditions.Count > 0,
            // These are alternatives: a flask fires when any one of them is true.
            MatchAny = conditions.Count > 1,
            Conditions = conditions
        };
    }
}
