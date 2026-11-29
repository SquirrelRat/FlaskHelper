using System.Collections.Generic;
using System.Windows.Forms;
using ExileCore.Shared.Attributes;
using ExileCore.Shared.Interfaces;
using ExileCore.Shared.Nodes;
using Newtonsoft.Json;

namespace FlaskHelper;

public class FlaskHelperSettings : ISettings
{
    [Menu("Enable")]
    public ToggleNode Enable { get; set; } = new(false);

    [IgnoreMenu]
    public GeneralSettings General { get; set; } = new();
    [IgnoreMenu]
    public UsageSettings Usage { get; set; } = new();

    /// <summary>Key and switch per flask slot. Everything else belongs to the flask type.</summary>
    [IgnoreMenu]
    public FlaskSlotSettings[] Slots { get; set; } = FlaskSlotSettings.CreateDefaults();

    /// <summary>One profile per flask base name, so swapping flasks keeps the settings.</summary>
    [JsonProperty(ObjectCreationHandling = ObjectCreationHandling.Replace)]
    [IgnoreMenu]
    public Dictionary<string, FlaskProfile> Profiles { get; set; } = new();

    [IgnoreMenu]
    public SafetySettings Safety { get; set; } = new();

    /// <summary>
    /// Replace, not append: without this Newtonsoft merges the file's rules into the initializer's list,
    /// so the list grew by two on every load.
    /// </summary>
    [JsonProperty(ObjectCreationHandling = ObjectCreationHandling.Replace)]
    [IgnoreMenu]
    public List<SafetyRuleSettings> SafetyRuleList { get; set; } = new();

    /// <summary>Bumped when the settings shape changes; used to seed defaults exactly once.</summary>
    [IgnoreMenu]
    public int SchemaVersion { get; set; }
}

public class FlaskSlotSettings
{
    public ToggleNode Enabled { get; set; } = new(true);
    public HotkeyNodeV2 Hotkey { get; set; } = new(Keys.D1);

    public static FlaskSlotSettings[] CreateDefaults()
    {
        var keys = new[] { Keys.D1, Keys.D2, Keys.D3, Keys.D4, Keys.D5 };
        var slots = new FlaskSlotSettings[5];
        for (var i = 0; i < slots.Length; i++)
            slots[i] = new FlaskSlotSettings { Hotkey = new HotkeyNodeV2(keys[i]) };

        return slots;
    }
}

public class SafetyRuleSettings
{
    public ToggleNode Enabled { get; set; } = new(false);
    public ToggleNode MatchAny { get; set; } = new(true);
    public SafetyAction Action { get; set; } = SafetyAction.LogOut;
    public List<TriggerInstance> Conditions { get; set; } = new();

    public static List<SafetyRuleSettings> CreateDefaults()
    {
        return new List<SafetyRuleSettings>
        {
            new()
            {
                Enabled = new(false),
                Action = SafetyAction.LogOut,
                Conditions = new List<TriggerInstance>
                {
                    new() { Kind = TriggerKind.LowLife, Percent = 22 }
                }
            },
            new()
            {
                Enabled = new(false),
                Action = SafetyAction.CloseClient,
                MatchAny = new(true),
                Conditions = new List<TriggerInstance>
                {
                    new() { Kind = TriggerKind.OutOfLifeFlasks },
                    new() { Kind = TriggerKind.LowLife, Percent = 65 }
                }
            }
        };
    }
}

public class GeneralSettings
{
    [Menu(null, "How many times a second the flasks are checked.")]
    public RangeNode<int> TicksPerSecond { get; set; } = new(10, 1, 30);

    [Menu(null, "Use flasks in the hideout too.")]
    public ToggleNode EnableInHideout { get; set; } = new(false);

    [Menu(null, "Log every decision.")]
    public ToggleNode Debug { get; set; } = new(false);
}

public class UsageSettings
{
    [Menu(null, "Do not use a flask while its effect is still on you.")]
    public ToggleNode DontUseWhileActive { get; set; } = new(true);

    [Menu(null, "Instant flasks may still be used for emergency recovery while their effect is active.")]
    public ToggleNode InstantOverride { get; set; } = new(false);

    [Menu(null, "Minimum milliseconds between two uses of the same flask.")]
    public RangeNode<int> MinMsBetweenUses { get; set; } = new(1000, 0, 5000);
}

public class SafetySettings
{
    [Menu(null, "Master switch for the safety rules and the panic key.")]
    public ToggleNode Enabled { get; set; } = new(false);

    [Menu(null, "Milliseconds after entering an area before the safety rules arm.")]
    public RangeNode<int> GraceMs { get; set; } = new(2000, 0, 10000);

    [Menu(null, "Log what the safety rules would do instead of doing it.")]
    public ToggleNode DryRun { get; set; } = new(false);

    [Menu(null, "Quits immediately, whatever the lane is doing.")]
    public HotkeyNodeV2 PanicKey { get; set; } = new(Keys.F4);
}
