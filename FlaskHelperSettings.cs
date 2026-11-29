using ExileCore.Shared.Attributes;
using ExileCore.Shared.Interfaces;
using ExileCore.Shared.Nodes;

namespace FlaskHelper;

public class FlaskHelperSettings : ISettings
{
    [Menu("Enable")]
    public ToggleNode Enable { get; set; } = new(false);
}
