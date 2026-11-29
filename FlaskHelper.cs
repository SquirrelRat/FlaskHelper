using System;
using System.Collections.Generic;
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
    private readonly Dictionary<string, long> _dryRunLogged = new();
    private Coroutine _routine;
    private IntPtr _windowHandle;
    private long _areaEnteredAt;
    private bool _safetyArmed = true;
    private bool _bossMode;
    private bool _inTown;
    private bool _inHideout;
    private bool _barSeeded;
    private BarDecision _lastDecision = new();

    public override bool Initialise()
    {
        Name = "FlaskHelper";
        _data = FlaskDataFiles.Load(DirectoryFullName + "/FlaskData/", m => LogError(m, 10));
        _windowHandle = GameController.Window.Process.MainWindowHandle;

        for (var i = 0; i < _lastUseMs.Length; i++)
            _lastUseMs[i] = NeverUsed;

        if (Settings.FlaskBar == null || Settings.FlaskBar.Length != 5)
            Settings.FlaskBar = FlaskSlotSettings.CreateDefaults();

        SanitizeSafetyRules();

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

    /// <summary>
    /// Drops rules that cannot run - an unknown action or an empty condition list - so a settings file
    /// written by an older model cannot leave dead cards behind.
    /// </summary>
    private void SanitizeSafetyRules()
    {
        Settings.SafetyRuleList?.RemoveAll(rule =>
            rule == null
            || rule.Enabled == null
            || rule.MatchAny == null
            || rule.Conditions == null
            || rule.Conditions.Count == 0
            || !System.Enum.IsDefined(typeof(SafetyAction), rule.Action));

        if (Settings.SafetyRuleList == null || Settings.SafetyRuleList.Count == 0)
            Settings.SafetyRuleList = SafetyRuleSettings.CreateDefaults();
    }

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

            var snapshot = _snapshot.Build(GameController, _data, null);
            if (snapshot.Health.IsDead)
                return;

            SeedBarFromFlasks(snapshot.Flasks);

            if (_inTown || (_inHideout && !Settings.General.EnableInHideout.Value))
                return;

            var usage = new UsageView
            {
                DontUseWhileActive = Settings.Usage.DontUseWhileActive.Value,
                InstantOverride = Settings.Usage.InstantOverride.Value,
                MinMsBetweenUses = Settings.Usage.MinMsBetweenUses.Value
            };

            var slots = BuildSlotStates();
            var now = Environment.TickCount64;
            var decision = FlaskBarEngine.Decide(snapshot.Flasks, slots, snapshot, usage, now, _lastUseMs, _bossMode,
                _data.Debuffs);

            _lastDecision = decision;

            if (decision.Slot is not int slot || slot < 0 || slot >= Settings.FlaskBar.Length)
                return;

            _lastUseMs[slot] = now;
            PressFlaskKey(slot);

            if (Settings.General.Debug.Value)
                LogMessage("FlaskHelper: slot " + (slot + 1) + " because " + decision.Detail, 2);
        }
        catch (Exception e)
        {
            LogError("FlaskHelper: " + e.Message, 5);
        }
    }

    /// <summary>
    /// First time the bar is readable, write a condition for every flask from what it actually is, so the
    /// plugin does something sensible before the user touches anything.
    /// </summary>
    private void SeedBarFromFlasks(IReadOnlyList<FlaskView> flasks)
    {
        if (_barSeeded || flasks == null || flasks.Count == 0)
            return;

        for (var i = 0; i < flasks.Count; i++)
        {
            var flask = flasks[i];
            if (flask.Slot < 0 || flask.Slot >= Settings.FlaskBar.Length)
                continue;

            var slot = Settings.FlaskBar[flask.Slot];
            if (slot.Conditions != null && slot.Conditions.Count > 0)
                continue;

            var setup = FlaskBarSetup.ForFlask(flask);
            slot.Conditions = setup.Conditions;
            slot.MatchAny.Value = setup.MatchAny;
            slot.Enabled.Value = setup.Enabled;
        }

        _barSeeded = true;
        LogMessage("FlaskHelper: read the flask bar and wrote a condition for each flask.", 5);
    }

    private SlotState[] BuildSlotStates()
    {
        var states = new SlotState[Settings.FlaskBar.Length];
        for (var i = 0; i < states.Length; i++)
        {
            var slot = Settings.FlaskBar[i];
            states[i] = new SlotState
            {
                Enabled = slot.Enabled.Value,
                SkipInBossMode = slot.SkipInBossMode.Value,
                MatchAny = slot.MatchAny.Value,
                ReservedUses = slot.ReservedUses.Value,
                Conditions = slot.Conditions
            };
        }

        return states;
    }

    private bool PressFlaskKey(int slot)
    {
        try
        {
            // One WM_KEYDOWN per use: two messages use the flask twice and SendInput is ignored.
            Input.KeyDown(Settings.FlaskBar[slot].Hotkey.Value.Key, _windowHandle);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private void RunSafetyLane()
    {
        try
        {
            if (!Settings.Safety.Enabled.Value)
                return;

            if (Settings.Safety.PanicKey.PressedOnce())
            {
                FireSafety(SafetyAction.LogOut, "panic key", "pressed");
                return;
            }

            if (!_safetyArmed)
                return;

            if (GameController.IsLoading || !GameController.Game.IngameState.ServerData.IsInGame)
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

            var decision = SafetyEngine.Evaluate(snapshot, BuildSafetyRules(), view, Environment.TickCount64, _data.Debuffs);
            if (!decision.Fire)
                return;

            if (Settings.Safety.DryRun.Value)
            {
                var now = Environment.TickCount64;
                if (_dryRunLogged.TryGetValue(decision.RuleName ?? "", out var last) && now - last < 5000)
                    return;

                _dryRunLogged[decision.RuleName ?? ""] = now;
                LogMessage("FlaskHelper: dry run, would " + (decision.Action == SafetyAction.CloseClient ? "close the client" : "log out")
                    + " via " + decision.RuleName + " (" + decision.Detail + ")", 5);
                return;
            }

            FireSafety(decision.Action, decision.RuleName, decision.Detail);
        }
        catch (Exception e)
        {
            LogError("FlaskHelper safety lane: " + e.Message, 5);
        }
    }

    private List<SafetyRuleState> BuildSafetyRules()
    {
        var rules = new List<SafetyRuleState>();
        foreach (var rule in Settings.SafetyRuleList)
        {
            if (rule == null)
                continue;

            rules.Add(new SafetyRuleState
            {
                Enabled = rule.Enabled.Value,
                MatchAny = rule.MatchAny.Value,
                Action = rule.Action,
                Conditions = rule.Conditions
            });
        }

        return rules;
    }

    private bool SafetyNeedsFlasks()
    {
        foreach (var rule in Settings.SafetyRuleList)
        {
            if (rule?.Conditions == null)
                continue;

            foreach (var condition in rule.Conditions)
            {
                if (condition != null && condition.Kind == TriggerKind.OutOfLifeFlasks)
                    return true;
            }
        }

        return false;
    }

    private void FireSafety(SafetyAction action, string ruleName, string detail)
    {
        _safetyArmed = false;
        var pid = GameController.Window.Process.Id;

        if (action == SafetyAction.CloseClient)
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
                ? "FlaskHelper: " + ruleName + " fired but no established game connection was found. Nothing happened."
                : "FlaskHelper: " + ruleName + " fired but SetTcpEntry failed. Is the HUD running as administrator?", 10);
            return;
        }

        LogMessage("FlaskHelper: logged out via " + ruleName + " (" + detail + "), dropped " + killed + " connection(s).", 10);
    }
}

