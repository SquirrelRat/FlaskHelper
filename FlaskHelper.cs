using System;
using System.Collections.Generic;
using ExileCore;
using ExileCore.PoEMemory.MemoryObjects;
using ExileCore.Shared;

namespace FlaskHelper;

public partial class FlaskHelper : BaseSettingsPlugin<FlaskHelperSettings>
{
    private const string RoutineName = "FlaskHelper";
    private const int CurrentSchemaVersion = 3;
    private const long NeverUsed = -1000000000L;

    private FlaskDataFiles _data;
    private readonly GameSnapshot _snapshot = new();
    private readonly long[] _lastUseMs = new long[5];
    private readonly Dictionary<string, long> _dryRunLogged = new();
    private Coroutine _routine;
    private IntPtr _windowHandle;
    private long _areaEnteredAt;
    private bool _safetyArmed = true;
    private bool _inTown;
    private bool _inHideout;
    private bool _hadReading;
    private long _lastPressFailureLogged;
    private bool _logoutBrokenLogged;

    // The render thread owns these; the coroutine only reads the references.
    private volatile SlotState[] _slotStates = Array.Empty<SlotState>();
    private long _slotStatesBuiltAt;

    public override bool Initialise()
    {
        Name = "FlaskHelper";
        _data = FlaskDataFiles.Load(DirectoryFullName + "/FlaskData/", m => LogError(m, 10));
        _windowHandle = GameController.Window.Process.MainWindowHandle;

        for (var i = 0; i < _lastUseMs.Length; i++)
            _lastUseMs[i] = NeverUsed;

        RepairSettings();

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

        // A reload leaves the previous instance's coroutine running under the same name; stopping it
        // first is what stops two loops pressing the same flasks.
        Core.ParallelRunner.FindByName(RoutineName)?.Done();
        _routine = new Coroutine(OnTick, new WaitTime(1000 / Math.Max(1, Settings.General.TicksPerSecond.Value)), this, RoutineName);
        Core.ParallelRunner.Run(_routine);

        RememberArea(GameController.Area?.CurrentArea);
        _areaEnteredAt = Environment.TickCount64;
        return true;
    }

    /// <summary>
    /// Hands a settings file from an older or hand-edited state back a working shape, telling the log
    /// once when it does, instead of throwing during load.
    /// </summary>
    private void RepairSettings()
    {
        var repaired = false;

        if (Settings.General == null) { Settings.General = new GeneralSettings(); repaired = true; }
        if (Settings.Usage == null) { Settings.Usage = new UsageSettings(); repaired = true; }
        if (Settings.Safety == null) { Settings.Safety = new SafetySettings(); repaired = true; }
        if (Settings.Profiles == null) { Settings.Profiles = new Dictionary<string, FlaskProfile>(); repaired = true; }

        if (Settings.Slots == null || Settings.Slots.Length != 5)
        {
            Settings.Slots = FlaskSlotSettings.CreateDefaults();
            repaired = true;
        }
        else
        {
            for (var i = 0; i < Settings.Slots.Length; i++)
            {
                if (Settings.Slots[i] != null)
                    continue;

                Settings.Slots[i] = new FlaskSlotSettings { Hotkey = new ExileCore.Shared.Nodes.HotkeyNodeV2(System.Windows.Forms.Keys.D1 + i) };
                repaired = true;
            }
        }

        var firstRun = Settings.SchemaVersion < CurrentSchemaVersion;
        Settings.SafetyRuleList?.RemoveAll(rule =>
            rule == null
            || rule.Enabled == null
            || rule.MatchAny == null
            || rule.Conditions == null
            || rule.Conditions.Count == 0
            || !Enum.IsDefined(typeof(SafetyAction), rule.Action));

        if (Settings.SafetyRuleList == null)
            Settings.SafetyRuleList = new List<SafetyRuleSettings>();

        // Dedupe is a migration repair only: under the current schema a duplicate is the user's.
        if (firstRun)
        {
            var removed = RemoveDuplicateSafetyRules();
            if (removed > 0)
                LogMessage("FlaskHelper: removed " + removed + " duplicate safety rules left by an older load.", 5);
        }

        // Defaults are seeded once, on the first run of this schema. After that an empty list means the
        // user deleted them, and they stay deleted.
        if (firstRun && Settings.SafetyRuleList.Count == 0)
        {
            Settings.SafetyRuleList = SafetyRuleSettings.CreateDefaults();
            LogMessage("FlaskHelper: first run, added the two safety rules (both off).", 5);
            repaired = true;
        }

        // v3: an older dedupe pass could remove the close-client default. Put it back once, switched off.
        if (Settings.SchemaVersion < 3 && !HasCloseClientRule())
        {
            foreach (var rule in SafetyRuleSettings.CreateDefaults())
            {
                if (rule.Action != SafetyAction.CloseClient)
                    continue;

                Settings.SafetyRuleList.Add(rule);
                LogMessage("FlaskHelper: restored the missing close-client safety rule (off).", 5);
                repaired = true;
            }
        }

        Settings.SchemaVersion = CurrentSchemaVersion;

        if (repaired)
            LogMessage("FlaskHelper: repaired an incomplete settings file.", 5);
    }

    /// <summary>
    /// An earlier loader merged the settings file into the defaults, which stacked identical rules on
    /// every load. Two rules that would behave identically are the same rule; keep the first.
    /// </summary>
    private bool HasCloseClientRule()
    {
        foreach (var rule in Settings.SafetyRuleList)
        {
            if (rule != null && rule.Action == SafetyAction.CloseClient)
                return true;
        }

        return false;
    }

    private int RemoveDuplicateSafetyRules()
    {
        var seen = new HashSet<string>();
        var removed = 0;

        for (var i = Settings.SafetyRuleList.Count - 1; i >= 0; i--)
        {
            var rule = Settings.SafetyRuleList[i];
            var key = SafetySignature(rule);
            if (seen.Add(key))
                continue;

            Settings.SafetyRuleList.RemoveAt(i);
            removed++;
        }

        return removed;
    }

    private static string SafetySignature(SafetyRuleSettings rule)
    {
        var parts = new List<string> { rule.Action.ToString(), rule.MatchAny.Value ? "any" : "all" };
        foreach (var condition in rule.Conditions)
        {
            if (condition == null)
                continue;

            parts.Add(condition.Kind + ":" + condition.Percent + ":" + condition.FlatValue + ":" + condition.MinStacks
                      + ":" + condition.Count + ":" + condition.Distance + ":" + condition.Ms
                      + ":" + condition.CountNormal + condition.CountMagic + condition.CountRare + condition.CountUnique
                      + ":" + condition.OnlyAttackable + condition.IgnoreFullHealthUniques);
        }

        parts.Sort(StringComparer.Ordinal);
        return string.Join("|", parts);
    }

    public override void AreaChange(AreaInstance area)
    {
        _snapshot.ClearArea();
        _areaEnteredAt = Environment.TickCount64;
        _safetyArmed = true;
        _dryRunLogged.Clear();
        RememberArea(area);
    }

    private void RememberArea(AreaInstance area)
    {
        if (area == null)
            return;

        _inTown = area.IsTown;
        _inHideout = area.IsHideout;
    }

    public override void Render()
    {
        if (!Settings.Enable.Value)
            return;

        // Entity and inventory walking is main-thread work; the coroutine reads the copies.
        var now = Environment.TickCount64;
        _snapshot.Refresh(GameController, _data, now);

        // A transition blanks the reading for as long as the player entity is unreadable, which can
        // outlast the area's grace (the area event fires after the transition starts, not before it).
        // Restarting the clock on the first good reading after such a stretch means a rule only ever
        // fires on readings taken since the game became readable again.
        var reading = _snapshot.HasReading && _snapshot.LatestAgeMs(now) <= 400;
        if (reading && !_hadReading)
            _areaEnteredAt = now;

        _hadReading = reading;

        RebuildSlotStates(now);

        RunSafetyLane();
    }

    private void RebuildSlotStates(long now)
    {
        if (now - _slotStatesBuiltAt < 100)
            return;

        _slotStatesBuiltAt = now;

        var flasks = _snapshot.Flasks;
        SeedProfiles(flasks);

        var slots = Settings.Slots;
        if (slots == null)
            return;

        var enabled = new bool[slots.Length];
        for (var i = 0; i < slots.Length; i++)
            enabled[i] = slots[i] != null && slots[i].Enabled.Value;

        _slotStates = FlaskBarEngine.BuildSlots(flasks, enabled, Settings.Profiles);
    }

    /// <summary>
    /// Main thread: a flask type seen for the first time gets its profile, and an old profile picks up
    /// rows for capabilities it was written before.
    /// </summary>
    private void SeedProfiles(IReadOnlyList<FlaskView> flasks)
    {
        if (flasks == null || flasks.Count == 0 || Settings.Profiles == null)
            return;

        for (var i = 0; i < flasks.Count; i++)
        {
            var flask = flasks[i];
            var key = FlaskProfiles.Key(flask);
            if (string.IsNullOrEmpty(key))
                continue;

            if (!Settings.Profiles.TryGetValue(key, out var profile) || profile == null)
            {
                Settings.Profiles[key] = FlaskProfiles.Create(flask);
                LogMessage("FlaskHelper: wrote a profile for " + key, 5);
                continue;
            }

            FlaskProfiles.EnsureRows(profile, flask);
        }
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

            if (_inTown || (_inHideout && !Settings.General.EnableInHideout.Value))
                return;

            var player = GameController.Player;
            if (player == null || player.Address == 0 || !player.IsValid)
                return;

            var snapshot = _snapshot.Latest;

            if (snapshot.Health.IsDead || !snapshot.HasReading)
                return;

            var slots = _slotStates;
            if (slots.Length == 0)
                return;

            var usage = new UsageView
            {
                DontUseWhileActive = Settings.Usage.DontUseWhileActive.Value,
                InstantOverride = Settings.Usage.InstantOverride.Value,
                MinMsBetweenUses = Settings.Usage.MinMsBetweenUses.Value
            };

            var now = Environment.TickCount64;
            var decision = FlaskBarEngine.Decide(snapshot.Flasks, slots, snapshot, usage, now, _lastUseMs,
                snapshot.BossEngaged, _data.Debuffs);

            if (decision.Slot is not int slot || slot < 0 || slot >= _lastUseMs.Length)
                return;

            // Only a press that reached the game counts as a use, so a failed one does not eat the cooldown.
            if (!PressFlaskKey(slot))
                return;

            _lastUseMs[slot] = now;

            if (Settings.General.Debug.Value)
                LogMessage("FlaskHelper: slot " + (slot + 1) + " because " + decision.Detail, 2);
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
        catch (Exception e)
        {
            var now = Environment.TickCount64;
            if (now - _lastPressFailureLogged > 10000)
            {
                _lastPressFailureLogged = now;
                LogError("FlaskHelper: could not press the flask key: " + e.Message, 5);
            }

            return false;
        }
    }

    private void RunSafetyLane()
    {
        try
        {
            if (Settings.Safety.PanicKey.PressedOnce())
            {
                FireSafety(SafetyAction.LogOut, "panic key", "pressed");
                return;
            }

            if (!Settings.Safety.Enabled.Value)
                return;

            if (!_safetyArmed)
                return;

            if (GameController.IsLoading || !GameController.Game.IngameState.ServerData.IsInGame)
                return;

            var area = GameController.Area?.CurrentArea;
            var view = new SafetyView
            {
                Armed = _safetyArmed,
                DryRun = Settings.Safety.DryRun.Value,
                AreaEnteredMs = _areaEnteredAt,
                GraceMs = Settings.Safety.GraceMs.Value,
                InPeacefulArea = area == null || area.IsPeaceful || area.IsTown || area.IsHideout,
                IsLoading = false
            };

            var snapshot = _snapshot.Latest;

            if (snapshot == null || !snapshot.HasReading || snapshot.Health.IsDead)
                return;

            var now = Environment.TickCount64;
            // A snapshot the refresh has not rewritten recently predates the transition: refuse it.
            if (_snapshot.LatestAgeMs(now) > 400)
                return;

            var decision = SafetyEngine.Evaluate(snapshot, BuildSafetyRules(), view, now, _data.Debuffs);
            if (!decision.Fire)
                return;

            if (Settings.Safety.DryRun.Value)
            {
                var key = decision.RuleName ?? "";
                if (_dryRunLogged.TryGetValue(key, out var last) && now - last < 5000)
                    return;

                _dryRunLogged[key] = now;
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

    private void FireSafety(SafetyAction action, string ruleName, string detail)
    {
        if (action == SafetyAction.CloseClient)
        {
            LogMessage("FlaskHelper: " + ruleName + " (" + detail + "), closing the game client.", 10);
            try
            {
                GameController.Window.Process.Kill();
                _safetyArmed = false;
            }
            catch (Exception e)
            {
                // Stay armed so the rule can try again rather than spending the area's only shot.
                LogError("FlaskHelper: could not close the client: " + e.Message, 10);
            }

            return;
        }

        if (!NetLogout.IsElevated)
        {
            if (!_logoutBrokenLogged)
            {
                _logoutBrokenLogged = true;
                LogError("FlaskHelper: " + ruleName + " fired, but this HUD is not running as administrator, "
                         + "so it cannot drop the game connection. Restart the HUD as administrator. "
                         + "The rule stays armed and keeps trying.", 15);
            }

            return;
        }

        var killed = NetLogout.Kill(GameController.Window.Process.Id, out var rows, out var error);

        if (killed == 0)
        {
            LogError("FlaskHelper: " + ruleName + " fired but the logout failed: " + error
                     + (rows != null && rows.Count > 0 ? " | " + string.Join("; ", rows) : ""), 10);

            // Stay armed: a failed logout must not spend the area's only shot.
            return;
        }

        _safetyArmed = false;
        LogMessage("FlaskHelper: logged out via " + ruleName + " (" + detail + "), dropped " + killed + " of "
                   + rows.Count + " connection(s): " + string.Join("; ", rows), 10);
    }
}
