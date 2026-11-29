using System.Collections.Generic;
using System.Windows.Forms;
using ExileCore.Shared.Attributes;
using ExileCore.Shared.Interfaces;
using ExileCore.Shared.Nodes;

namespace FlaskHelper;

public class FlaskHelperSettings : ISettings
{
    [Menu("Enable")]
    public ToggleNode Enable { get; set; } = new(false);

    public GeneralSettings General { get; set; } = new();
    public UsageSettings Usage { get; set; } = new();

    public List<TriggerInstance> Triggers { get; set; } = new();
    public List<Rule> Rules { get; set; } = new();
    public List<Rule> SafetyRules { get; set; } = new();
    public SafetySettings Safety { get; set; } = new();

    public SlotSettings[] Slots { get; set; } =
    {
        new SlotSettings(Keys.D1),
        new SlotSettings(Keys.D2),
        new SlotSettings(Keys.D3),
        new SlotSettings(Keys.D4),
        new SlotSettings(Keys.D5)
    };
}

public class GeneralSettings
{
    [Menu(null, "How many times a second the flask rules are checked.")]
    public RangeNode<int> TicksPerSecond { get; set; } = new(10, 1, 30);

    [Menu(null, "Use flasks in the hideout too.")]
    public ToggleNode EnableInHideout { get; set; } = new(false);

    [Menu(null, "Log every decision.")]
    public ToggleNode Debug { get; set; } = new(false);

    [Menu(null, "Toggles boss mode: rules marked for it are skipped.")]
    public HotkeyNodeV2 BossingModeHotkey { get; set; } = new(Keys.T);
}

public class UsageSettings
{
    [Menu(null, "Do not use a flask while its effect is still on you.")]
    public ToggleNode DontUseWhileActive { get; set; } = new(true);

    [Menu(null, "Instant flasks may still be used for emergency recovery while their effect is active.")]
    public ToggleNode InstantOverride { get; set; } = new(false);

    [Menu(null, "Minimum milliseconds between two uses of the same flask.")]
    public RangeNode<int> MinMsBetweenUses { get; set; } = new(1000, 0, 5000);

    [Menu(null, "Life and hybrid flasks are only used for life recovery, never for defence or offence.")]
    public ToggleNode LifeFlasksStayForLife { get; set; } = new(false);
}

public class SafetySettings
{
    [Menu(null, "Master switch for the safety lane and the panic key.")]
    public ToggleNode Enabled { get; set; } = new(false);

    [Menu(null, "Milliseconds after entering an area before the lane arms.")]
    public RangeNode<int> GraceMs { get; set; } = new(2000, 0, 10000);

    [Menu(null, "Log what the lane would do instead of doing it.")]
    public ToggleNode DryRun { get; set; } = new(false);

    [Menu(null, "Quits immediately, whatever the lane is doing.")]
    public HotkeyNodeV2 PanicKey { get; set; } = new(Keys.F4);
}

public class SlotSettings
{
    public SlotSettings()
    {
    }

    public SlotSettings(Keys key)
    {
        Hotkey = new HotkeyNodeV2(key);
    }

    public ToggleNode Enabled { get; set; } = new(true);
    public HotkeyNodeV2 Hotkey { get; set; } = new(Keys.D1);
    public RangeNode<int> ReservedUses { get; set; } = new(0, 0, 5);
}
