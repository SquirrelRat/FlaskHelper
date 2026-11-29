using System;
using System.Collections.Generic;
using System.Diagnostics;
using ExileCore;
using ExileCore.PoEMemory.Components;
using ExileCore.PoEMemory.MemoryObjects;
using ExileCore.Shared.Enums;

namespace FlaskHelper;

/// <summary>
/// Builds the state the rules read. Everything that walks the entity list or the inventory happens in
/// <see cref="Refresh"/>, which is called from the render thread; the flask coroutine only reads the
/// copies this class holds.
/// </summary>
public sealed class GameSnapshot
{
    /// <summary>Nothing in the rules looks further than this, so the scan stops here.</summary>
    private const double MaxMonsterDistance = 1500;

    private readonly Stopwatch _moving = new();

    // Copy-on-write: the worker reads a reference that is never mutated in place, so no lock is needed
    // and a list it holds stays valid while the render thread builds the next one.
    private volatile List<MonsterView> _monsters = new();
    private volatile List<FlaskView> _flasks = new();
    private volatile PlayerSnapshot _latest = new();
    private long _monstersRefreshedAt;
    private long _flasksRefreshedAt;
    private long _snapshotRefreshedAt;

    public IReadOnlyList<FlaskView> Flasks => _flasks;

    /// <summary>The state the rules read. Built here, on the render thread, so nothing else reads entities.</summary>
    public PlayerSnapshot Latest => _latest;

    public void ClearArea()
    {
        _monsters = new List<MonsterView>();
        _moving.Reset();
        _monstersRefreshedAt = 0;
    }

    /// <summary>Called from the render thread only: it walks the entity list and the inventory.</summary>
    public void Refresh(ExileCore.GameController gameController, FlaskDataFiles data, long nowMs)
    {
        if (gameController == null)
            return;

        var player = gameController.Player;
        if (player == null || player.Address == 0 || !player.IsValid)
            return;

        if (nowMs - _monstersRefreshedAt >= 90)
        {
            _monstersRefreshedAt = nowMs;
            _monsters = BuildMonsters(gameController, player);
        }

        if (nowMs - _flasksRefreshedAt >= 150)
        {
            _flasksRefreshedAt = nowMs;
            _flasks = FlaskInventory.ReadAll(gameController, data, null);
        }

        if (nowMs - _snapshotRefreshedAt >= 80)
        {
            _snapshotRefreshedAt = nowMs;
            _latest = Build(gameController);
        }
    }

    private static List<MonsterView> BuildMonsters(ExileCore.GameController gameController, Entity player)
    {
        var result = new List<MonsterView>();

        if (!gameController.EntityListWrapper.ValidEntitiesByType.TryGetValue(EntityType.Monster, out var loaded)
            || loaded == null)
            return result;

        var playerPos = player.PosNum;

        for (var i = 0; i < loaded.Count; i++)
        {
            var monster = loaded[i];
            if (monster == null || !monster.IsValid || !monster.IsAlive || !monster.IsHostile)
                continue;

            var position = monster.PosNum;
            var dx = playerPos.X - position.X;
            var dy = playerPos.Y - position.Y;
            var distanceSquared = (double)dx * dx + (double)dy * dy;

            if (distanceSquared > MaxMonsterDistance * MaxMonsterDistance)
                continue;

            var magic = monster.GetComponent<ObjectMagicProperties>();
            if (magic == null)
                continue;

            var life = monster.GetComponent<Life>();
            var tier = ConvertTier(magic.Rarity);
            var lifeFraction = life == null || life.MaxHP <= 0 ? 1f : life.CurHP / (float)life.MaxHP;

            result.Add(new MonsterView
            {
                Tier = tier,
                DistanceSquared = distanceSquared,
                IsFullHealthUnique = tier == MonsterTier.Unique && lifeFraction > 0.995,
                IsUnattackable = !IsAttackable(monster)
            });
        }

        return result;
    }

    private PlayerSnapshot Build(ExileCore.GameController gameController)
    {
        var player = gameController?.Player;
        if (player == null || player.Address == 0 || !player.IsValid)
            return new PlayerSnapshot();

        var life = player.GetComponent<Life>();
        if (life == null)
            return new PlayerSnapshot();

        var maxLife = Math.Max(1, life.MaxHP);
        var health = new HealthView
        {
            LifePercent = life.CurHP / (float)maxLife * 100f,
            EsPercent = life.MaxES > 0 ? life.ESPercentage * 100f : 0f,
            HasEnergyShield = life.MaxES > 0,
            ManaPercent = life.MPPercentage * 100f,
            ManaValue = life.CurMana,
            IsDead = life.CurHP <= 0
        };

        var buffs = new List<string>();
        var charges = new Dictionary<string, int>();
        var buffComponent = player.GetComponent<Buffs>();
        var cycloning = false;
        if (buffComponent?.BuffsList != null)
        {
            foreach (var buff in buffComponent.BuffsList)
            {
                if (buff == null || string.IsNullOrEmpty(buff.Name))
                    continue;

                buffs.Add(buff.Name);
                charges[buff.Name] = buff.BuffCharges;

                if (!cycloning && string.Equals(buff.Name, "cyclone_channelled_stage", StringComparison.OrdinalIgnoreCase)
                    && float.IsInfinity(buff.Timer))
                    cycloning = true;
            }
        }

        UpdateMoving(player);

        return new PlayerSnapshot
        {
            Health = health,
            Buffs = buffs,
            BuffCharges = charges,
            Monsters = _monsters,
            MovingMs = _moving.ElapsedMilliseconds,
            Cycloning = cycloning,
            BossEngaged = AnyBossNearby(),
            Flasks = _flasks
        };
    }

    /// <summary>
    /// A hostile unique is a boss whether or not it can be hit at this instant: stasis and phase changes
    /// are exactly when the fight is on, so boss mode must not switch itself off there.
    /// </summary>
    private bool AnyBossNearby()
    {
        for (var i = 0; i < _monsters.Count; i++)
        {
            if (_monsters[i].Tier == MonsterTier.Unique)
                return true;
        }

        return false;
    }

    private static bool IsAttackable(Entity entity)
    {
        var targetable = entity.GetComponent<Targetable>();
        if (targetable != null && !targetable.isTargetable)
            return false;

        var stats = entity.GetComponent<Stats>();
        if (stats?.StatDictionary != null
            && stats.StatDictionary.TryGetValue(GameStat.CannotBeDamaged, out var cannotBeDamaged)
            && cannotBeDamaged != 0)
            return false;

        return true;
    }

    private static bool IsTravelingSkill(Actor actor)
    {
        var skill = actor.CurrentAction?.Skill;
        if (skill == null)
            return false;

        var displayName = skill.EffectsPerLevel?.SkillGemWrapper?.ActiveSkill?.DisplayName;
        return displayName != null && TravelingSkills.Contains(displayName);
    }

    private static readonly HashSet<string> TravelingSkills = new()
    {
        "Blink Arrow", "Bodyswap", "Dash", "Flame Dash", "Frostblink", "Leap Slam", "Lightning Warp",
        "Mirror Arrow", "Phase Run", "Shield Charge", "Smoke Mine", "Vaal Lightning Warp",
        "Whirling Blades", "Withering Step"
    };

    private void UpdateMoving(Entity player)
    {
        var actor = player.GetComponent<Actor>();
        if (actor == null)
        {
            _moving.Reset();
            return;
        }

        if (actor.isMoving || (actor.isAttacking && IsTravelingSkill(actor)))
        {
            if (!_moving.IsRunning)
                _moving.Start();
        }
        else
        {
            _moving.Reset();
        }
    }

    private static MonsterTier ConvertTier(MonsterRarity rarity)
    {
        switch (rarity)
        {
            case MonsterRarity.Magic: return MonsterTier.Magic;
            case MonsterRarity.Rare: return MonsterTier.Rare;
            case MonsterRarity.Unique: return MonsterTier.Unique;
            default: return MonsterTier.Normal;
        }
    }
}
