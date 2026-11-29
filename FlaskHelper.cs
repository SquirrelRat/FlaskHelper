using System;
using ExileCore;
using ExileCore.PoEMemory.MemoryObjects;
using ExileCore.Shared;

namespace FlaskHelper;

public partial class FlaskHelper : BaseSettingsPlugin<FlaskHelperSettings>
{
    private const string RoutineName = "FlaskHelper";
    private const long NeverUsed = -1000000000L;

    private FlaskDataFiles _data;
    private readonly GameSnapshot _snapshot = new();
    private readonly long[] _lastUseMs = new long[5];
    private readonly long[] _lastFireMs = new long[64];
    private Coroutine _routine;
    private IntPtr _windowHandle;
    private long _areaEnteredAt;
    private bool _safetyArmed = true;
    private bool _bossMode;
    private bool _inTown;
    private bool _inHideout;
    private readonly System.Collections.Generic.Dictionary<string, long> _dryRunLogged = new();

    public override bool Initialise()
    {
        Name = "FlaskHelper";
        _data = FlaskDataFiles.Load(DirectoryFullName + "/FlaskData/", m => LogError(m, 10));
        _windowHandle = GameController.Window.Process.MainWindowHandle;

        for (var i = 0; i < _lastUseMs.Length; i++)
            _lastUseMs[i] = NeverUsed;

        for (var i = 0; i < _lastFireMs.Length; i++)
            _lastFireMs[i] = NeverUsed;

        if (Settings.Triggers == null || Settings.Triggers.Count == 0)
            Settings.Triggers = Defaults.Triggers();

        if (Settings.Rules == null || Settings.Rules.Count == 0)
            Settings.Rules = Defaults.FlaskRules();

        if (Settings.SafetyRules == null || Settings.SafetyRules.Count == 0)
            Settings.SafetyRules = Defaults.SafetyRules();

        Input.RegisterKey(Settings.General.BossingModeHotkey.Value);
        Settings.General.BossingModeHotkey.OnValueChanged += () => Input.RegisterKey(Settings.General.BossingModeHotkey.Value);
        Input.RegisterKey(Settings.Safety.PanicKey.Value);
        Settings.Safety.PanicKey.OnValueChanged += () => Input.RegisterKey(Settings.Safety.PanicKey.Value);

        Settings.Enable.OnValueChanged += (sender, enabled) =>
        {
            if (enabled)
                _routine?.Resume();
            else
                _routine?.Pause();
        };

        Settings.General.TicksPerSecond.OnValueChanged += (sender, value) =>
            _routine?.UpdateCondtion(new WaitTime(1000 / Math.Max(1, value)));

        _routine = new Coroutine(OnTick, new WaitTime(1000 / Math.Max(1, Settings.General.TicksPerSecond.Value)), this, RoutineName);
        Core.ParallelRunner.Run(_routine);

        _areaEnteredAt = Environment.TickCount64;
        return true;
    }

    public override void EntityAdded(Entity entityWrapper) => _snapshot.AddEntity(entityWrapper);

    public override void EntityRemoved(Entity entityWrapper) => _snapshot.RemoveEntity(entityWrapper);

    public override void AreaChange(AreaInstance area)
    {
        _snapshot.ClearArea();
        _areaEnteredAt = Environment.TickCount64;
        _safetyArmed = true;

        if (area == null)
            return;

        _inTown = area.IsTown;
        _inHideout = area.IsHideout;
    }

    public override void Render()
    {
        if (!Settings.Enable.Value)
            return;

        if (Settings.General.BossingModeHotkey.PressedOnce())
        {
            _bossMode = !_bossMode;
            LogMessage(_bossMode ? "FlaskHelper: boss mode on" : "FlaskHelper: boss mode off", 3);
        }

        RunSafetyLane();
    }

    private void RunSafetyLane()
    {
        try
        {
            if (!Settings.Safety.Enabled.Value)
                return;

            if (Settings.Safety.PanicKey.PressedOnce())
            {
                FireSafety(RuleAction.LogOut, "panic key", "pressed");
                return;
            }

            if (!_safetyArmed)
                return;

            if (GameController.IsLoading)
                return;

            if (!GameController.Game.IngameState.ServerData.IsInGame)
                return;

            var player = GameController.Player;
            if (player == null || player.Address == 0 || !player.IsValid)
                return;

            var life = player.GetComponent<ExileCore.PoEMemory.Components.Life>();
            if (life == null || life.CurHP <= 0)
                return;

            var area = GameController.Area.CurrentArea;
            var view = new SafetyView
            {
                Armed = _safetyArmed,
                DryRun = Settings.Safety.DryRun.Value,
                AreaEnteredMs = _areaEnteredAt,
                GraceMs = Settings.Safety.GraceMs.Value,
                InPeacefulArea = area == null || area.IsPeaceful || area.IsTown || area.IsHideout,
                IsLoading = false
            };

            var snapshot = new PlayerSnapshot
            {
                Health = new HealthView
                {
                    LifePercent = life.CurHP / (float)Math.Max(1, life.MaxHP) * 100f,
                    EsPercent = life.MaxES > 0 ? life.ESPercentage * 100f : 0f,
                    HasEnergyShield = life.MaxES > 0,
                    ManaPercent = life.MPPercentage * 100f,
                    ManaValue = life.CurMana,
                    IsDead = life.CurHP <= 0
                },
                Flasks = SafetyNeedsFlasks() ? FlaskInventory.ReadAll(GameController, _data, null) : Array.Empty<FlaskView>()
            };

            var decision = SafetyEngine.Evaluate(snapshot, Settings.Triggers, Settings.SafetyRules, view,
                Environment.TickCount64, _data.Debuffs);

            if (!decision.Fire)
                return;

            if (Settings.Safety.DryRun.Value)
            {
                var now = Environment.TickCount64;
                if (_dryRunLogged.TryGetValue(decision.RuleName ?? "", out var last) && now - last < 5000)
                    return;

                _dryRunLogged[decision.RuleName ?? ""] = now;
                LogMessage("FlaskHelper: dry run, would log out: " + decision.RuleName + " (" + decision.Detail + ")", 5);
                return;
            }

            FireSafety(decision.Action, decision.RuleName, decision.Detail);
        }
        catch (Exception e)
        {
            LogError("FlaskHelper safety lane: " + e.Message, 5);
        }
    }

    private bool SafetyNeedsFlasks()
    {
        var rules = Settings.SafetyRules;
        if (rules == null || Settings.Triggers == null)
            return false;

        foreach (var rule in rules)
        {
            if (rule?.TriggerIds == null)
                continue;

            foreach (var id in rule.TriggerIds)
            {
                var trigger = FindTrigger(id);
                if (trigger != null && trigger.Kind == TriggerKind.OutOfLifeFlasks)
                    return true;
            }
        }

        return false;
    }

    private void FireSafety(RuleAction action, string ruleName, string detail)
    {
        _safetyArmed = false;
        var pid = GameController.Window.Process.Id;

        if (action == RuleAction.CloseClient)
        {
            LogMessage("FlaskHelper: " + ruleName + " (" + detail + "), closing the game client.", 10);
            try
            {
                GameController.Window.Process.Kill();
            }
            catch (Exception e)
            {
                LogError("FlaskHelper: could not close the client: " + e.Message, 10);
            }

            return;
        }

        var killed = NetLogout.Kill(pid, out var rows);
        if (killed == 0)
        {
            LogError(rows.Count == 0
                ? "FlaskHelper: " + ruleName + " fired but no established game connection was found. Autoquit did nothing."
                : "FlaskHelper: " + ruleName + " fired but SetTcpEntry failed. Is the HUD running as administrator?", 10);
            return;
        }

        LogMessage("FlaskHelper: logged out via " + ruleName + " (" + detail + "), dropped " + killed + " connection(s): " + string.Join("; ", rows), 10);
    }

    private void OnTick()
    {
        try
        {
            if (!Settings.Enable.Value)
                return;

            if (GameController.IsLoading)
                return;

            if (!GameController.Game.IngameState.ServerData.IsInGame)
                return;

            var player = GameController.Player;
            if (player == null || player.Address == 0 || !player.IsValid)
                return;

            if (_inTown || (_inHideout && !Settings.General.EnableInHideout.Value))
                return;

            var snapshot = _snapshot.Build(GameController, _data, m => LogError(m, 10));
            if (snapshot.Health.IsDead)
                return;

            var usage = new UsageView
            {
                DontUseWhileActive = Settings.Usage.DontUseWhileActive.Value,
                InstantOverride = Settings.Usage.InstantOverride.Value,
                MinMsBetweenUses = Settings.Usage.MinMsBetweenUses.Value,
                LifeFlasksStayForLife = Settings.Usage.LifeFlasksStayForLife.Value
            };

            var slots = new SlotView[Settings.Slots.Length];
            for (var i = 0; i < slots.Length; i++)
            {
                slots[i] = new SlotView
                {
                    Enabled = Settings.Slots[i].Enabled.Value,
                    ReservedUses = Settings.Slots[i].ReservedUses.Value
                };
            }

            var now = Environment.TickCount64;
            var decision = RuleEngine.DecideFlask(snapshot, Settings.Triggers, Settings.Rules, slots, usage, now,
                _lastUseMs, _lastFireMs, _bossMode, _data.Debuffs);

            _lastDecision = decision;

            if (decision.Slot is not int slot || slot < 0 || slot >= Settings.Slots.Length)
                return;

            _lastUseMs[slot] = now;
            if (decision.RuleIndex is int ruleIndex && ruleIndex >= 0 && ruleIndex < _lastFireMs.Length)
                _lastFireMs[ruleIndex] = now;

            PressFlaskKey(slot);

            if (Settings.General.Debug.Value)
                LogMessage("FlaskHelper: " + decision.RuleName + " -> slot " + (slot + 1), 2);
        }
        catch (Exception e)
        {
            LogError("FlaskHelper: " + e.Message, 5);
        }
    }

    private bool PressFlaskKey(int slot)
    {
        try
        {
            // One WM_KEYDOWN per use: two messages use the flask twice and SendInput is ignored.
            Input.KeyDown(Settings.Slots[slot].Hotkey.Value.Key, _windowHandle);
            return true;
        }
        catch
        {
            return false;
        }
    }
}



