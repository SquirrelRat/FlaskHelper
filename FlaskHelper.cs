using System;
using ExileCore;
using ExileCore.PoEMemory.MemoryObjects;

namespace FlaskHelper;

public partial class FlaskHelper : BaseSettingsPlugin<FlaskHelperSettings>
{
    private FlaskDataFiles _data;
    private readonly GameSnapshot _snapshot = new();
    private long _areaEnteredAt;
    private bool _safetyArmed = true;

    public override bool Initialise()
    {
        Name = "FlaskHelper";
        _data = FlaskDataFiles.Load(DirectoryFullName + "/FlaskData/", m => LogError(m, 10));

        Input.RegisterKey(Settings.General.BossingModeHotkey.Value);
        Settings.General.BossingModeHotkey.OnValueChanged += () => Input.RegisterKey(Settings.General.BossingModeHotkey.Value);
        Input.RegisterKey(Settings.Safety.PanicKey.Value);
        Settings.Safety.PanicKey.OnValueChanged += () => Input.RegisterKey(Settings.Safety.PanicKey.Value);

        _areaEnteredAt = Environment.TickCount64;
        return true;
    }

    public override void EntityAdded(ExileCore.PoEMemory.MemoryObjects.Entity entityWrapper) => _snapshot.AddEntity(entityWrapper);

    public override void EntityRemoved(ExileCore.PoEMemory.MemoryObjects.Entity entityWrapper) => _snapshot.RemoveEntity(entityWrapper);

    public override void AreaChange(AreaInstance area)
    {
        _snapshot.ClearArea();
        _areaEnteredAt = Environment.TickCount64;
        _safetyArmed = true;
    }

    public override void Render()
    {
    }
}
