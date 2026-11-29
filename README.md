# FlaskHelper

Your flasks, with a condition on each one.

## What it is

Open the settings and you see the flasks that are actually in your bar, one line each. Click a line
to open that flask: what it is, how many uses it has, and the conditions that make it fire. The
plugin reads the bar itself, so on first run every flask already has a sensible
condition written from what it does - an instant life flask at 50% life, a regen life
flask at 65%, a bleed flask on bleeding, a speed flask after you have been moving.

There is no separate list of rules and no named triggers to keep in sync. A condition
lives on the flask type it belongs to, so two flasks of the same base name share one
profile; the hotkey belongs to the slot.

![The flask list](screenshots/flasks-list.png)

## How a decision is made

- Slot order is priority: the first flask in the bar whose conditions are met is used.
- Conditions on a flask are alternatives: the flask fires when any one of them is true. Every row has
  its own switch, and a switched-off row keeps its number but never fires.
- A flask is skipped when it has no charges above its reserved uses, when it was used inside the
  global cooldown, or when its own effect is still running (instant flasks ignore that last one if
  you allow it). Monster rows skip anything that cannot be hit right now, so a unique in stasis or
  between phases does not spend your flasks.

![An open flask: ailments, monster counting and its filters](screenshots/flask-detail.png)

## Logout

The safety tab is checked every frame, not on the flask tick. It arms only outside
town, hideout and other peaceful areas, waits a grace period after an area change,
and fires at most once per area.

It needs the HUD to run as administrator: it drops the game's connection with
`SetTcpEntry` on the established row only, which the game reads as a disconnect.
Nothing external to install.

Dry run logs what it would do. The panic key works regardless of arming, dry run and
whether the lane itself is switched on. Both shipped safety rules are off until you enable them.

## Data

`FlaskData/` holds `flaskinfo.json`, `FlaskBuffDetails.json` and `debuffPanel.json` -
the flask/mod/buff/debuff mapping the plugin reads. They ship with the plugin and stay
next to it.

## Tests

`Tests/` is a framework-free console project over `Core/`, which has no ExileCore
dependency. It is not shipped: keep the folder beside the plugin when building.

    dotnet run --project Tests -p:BaseIntermediateOutputPath=..\..\..\.build\fh-tests\obj\ -p:BaseOutputPath=..\..\..\.build\fh-tests\bin\

Build it outside the plugin folder: the HUD compiles every `.cs` it finds under the
plugin directory, generated `obj` files included.
