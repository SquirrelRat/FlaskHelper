# FlaskHelper

Flasks by rule, and a logout that actually works.

## What it is

A flask routine you describe instead of configure: every flask decision is one
rule, written as `when these things are true -> use this flask`. The numbers
behind "these things" live once, in a trigger library, so changing what "low
life" means changes it everywhere.

## Rules

- Rules run top to bottom. The first rule whose triggers all hold and whose
  flask is actually usable acts; a rule with no usable flask passes to the
  next one instead of starving the rest.
- Triggers are ANDed. Write two rules for an OR (the shipped mana rules are
  one for the percentage and one for the absolute floor).
- Guards on each rule: instant-only / regen-only, ignore an active flask
  effect, keep reserved uses, and skip in boss mode.

## Logout

The safety lane is checked every frame, not on the flask tick. It arms only
outside town, hideout and other peaceful areas, waits a grace period after an
area change, fires at most once per area, and logs why it did nothing when it
cannot act.

It needs the HUD to run as administrator: it drops the game's connection with
`SetTcpEntry` on the established row only, which the game reads as a
disconnect. Nothing external to install, no `cports.exe`.

Dry run logs what it would do. The panic key works regardless of arming and
dry run. Both shipped safety rules are off until you enable them.

## Data

`FlaskData/` holds `flaskinfo.json`, `FlaskBuffDetails.json` and
`debuffPanel.json` - the flask/mod/buff/debuff mapping the plugin reads. They
ship with the plugin and stay next to it.

## Tests

`Tests/` is a framework-free console project over `Core/`, which has no
ExileCore dependency:

    dotnet run --project Tests -p:BaseIntermediateOutputPath=..\..\..\.build\fh-tests\obj\ -p:BaseOutputPath=..\..\..\.build\fh-tests\bin\

Build it outside the plugin folder: the HUD compiles every `.cs` it finds
under the plugin directory, generated `obj` files included.
