using System;
using System.Collections.Generic;
using System.Diagnostics;
using ExileCore;
using ExileCore.PoEMemory.Components;
using ExileCore.PoEMemory.MemoryObjects;
using ExileCore.Shared.Enums;

namespace FlaskHelper;

public sealed class GameSnapshot
{
    private readonly object _monsterLock = new();
    private readonly List<Entity> _monsters = new();
    private readonly Stopwatch _moving = new();

    public void AddEntity(Entity entity)
    {
        if (entity == null || !entity.HasComponent<Monster>())
            return;

        lock (_monsterLock)
        {
            _monsters.Add(entity);
        }
    }

    public void RemoveEntity(Entity entity)
    {
        lock (_monsterLock)
        {
            _monsters.Remove(entity);
        }
    }

    public void ClearArea()
    {
        lock (_monsterLock)
        {
            _monsters.Clear();
        }

        _moving.Reset();
    }

    public PlayerSnapshot Build(ExileCore.GameController gameController, FlaskDataFiles data, Action<string> log)
    {
        var player = gameController.Player;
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

        var monsters = BuildMonsters(player);
        var bossEngaged = false;
        for (var i = 0; i < monsters.Count; i++)
        {
            if (monsters[i].Tier == MonsterTier.Unique && !monsters[i].IsFullHealthUnique)
            {
                bossEngaged = true;
                break;
            }
        }

        return new PlayerSnapshot
        {
            Health = health,
            Buffs = buffs,
            BuffCharges = charges,
            Monsters = monsters,
            MovingMs = _moving.ElapsedMilliseconds,
            Cycloning = cycloning,
            BossEngaged = bossEngaged,
            Flasks = FlaskInventory.ReadAll(gameController, data, log)
        };
    }

    public IReadOnlyList<MonsterView> BuildMonsters(Entity player)
    {
        var result = new List<MonsterView>();
        var playerPos = player.PosNum;

        List<Entity> loaded;
        lock (_monsterLock)
        {
            loaded = new List<Entity>(_monsters);
        }

        for (var i = 0; i < loaded.Count; i++)
        {
            var monster = loaded[i];
            if (monster == null || !monster.IsValid || !monster.IsAlive || !monster.IsHostile)
                continue;

            var magic = monster.GetComponent<ObjectMagicProperties>();
            if (magic == null)
                continue;

            var life = monster.GetComponent<Life>();
            var tier = ConvertTier(magic.Rarity);
            var position = monster.PosNum;
            var dx = playerPos.X - position.X;
            var dy = playerPos.Y - position.Y;

            result.Add(new MonsterView
            {
                Tier = tier,
                DistanceSquared = (double)dx * dx + (double)dy * dy,
                IsFullHealthUnique = tier == MonsterTier.Unique && (life == null || life.HPPercentage > 0.995)
            });
        }

        return result;
    }

    private static bool IsTravelingSkill(Actor actor)
    {
        var skill = actor.CurrentAction?.Skill;
        if (skill == null)
            return false;

        var displayName = skill.EffectsPerLevel?.SkillGemWrapper?.ActiveSkill?.DisplayName;
        return displayName != null && TravelingSkills.Contains(displayName);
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
}


