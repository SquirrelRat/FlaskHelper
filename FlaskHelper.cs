using ExileCore;

namespace FlaskHelper;

public partial class FlaskHelper : BaseSettingsPlugin<FlaskHelperSettings>
{
    public override bool Initialise()
    {
        Name = "FlaskHelper";
        return true;
    }

    public override void Render()
    {
    }
}
