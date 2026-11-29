namespace FlaskHelper;

public partial class FlaskHelper
{
    private void DrawGeneralTab()
    {
        SquirrelUi.SectionHeader("Plugin");
        Toggle("Enable", Settings.Enable, "enable");
        Toggle("Use flasks in hideout", Settings.General.EnableInHideout, "hideout");
        FlaskRows.NodeSlider(Settings.General.TicksPerSecond, "Checks per second", "ticks",
            "How many times a second the rules are checked. Lower is cheaper, higher reacts faster.");
        Toggle("Debug mode", Settings.General.Debug, "debug");

        SquirrelUi.SectionHeader("Flask usage");
        Toggle("Don't use while active", Settings.Usage.DontUseWhileActive, "dontActive",
            "A flask is not used again while its effect is still on you.");
        Toggle("Instant override", Settings.Usage.InstantOverride, "instantOver",
            "Instant flasks may still be used for emergency recovery while their effect is active.");
        FlaskRows.NodeSlider(Settings.Usage.MinMsBetweenUses, "Min ms between uses", "minMs",
            "Minimum time between two uses of the same flask. Set to 0 to disable.");

        SquirrelUi.SectionHeader("Boss mode");
        FlaskRows.Hotkey(Settings.General.BossingModeHotkey, "Boss mode hotkey", "bossKey",
            "Flasks marked 'skip in boss mode' stay quiet until the key is pressed again.");
    }
}
