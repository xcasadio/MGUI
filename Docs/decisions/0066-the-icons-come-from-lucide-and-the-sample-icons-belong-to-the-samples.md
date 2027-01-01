# ADR-0066: The icons come from Lucide, and the sample icons belong to the samples

- **Status**: Accepted
- **Date**: 2027-01-01
- **Source**: this chantier: the author agreed to replace the images that may not be distributed before a game is given to someone

## Context

`MGUI.Core` built `Icons/AngryMeteor_MilitaryIconsSet.png`, a sheet of unknown origin for which no licence was found, and `MGDesktop.LoadDefaultResources` registered cells of it under names such as `GoldMedal` or `SkullOpen`. Only `MGUI.Samples` and its tests used those names, yet every game that builds the content of `MGUI.Core` shipped the sheet.

The docking icons of `MGUI.Core` are drawn from Lucide icons and shipped without their licence text. The `panel-center` ones have no Lucide file of that name: they look like its `square`.

## Decision

- The sheet is deleted. `LoadDefaultResources` no longer registers `AngryMeteor` or any cell of it.
- `MGUI.Samples` has its own sheet, `Content/Icons/SampleIcons.png`, with the same cell positions, drawn from Lucide 1.98.0 icons (the steel floor is a filled square under `grid-2x2`). `SampleIcons.Register` gives the samples the names they use, and the sheet under `SampleIcons`. The names no sample used (`Gear`, `Emerald`, `SilverMedal`, `BronzeMedal`) are gone.
- The Lucide licence text (`Lucide.txt`, ISC, with the MIT notice of the icons derived from Feather) is copied next to the docking icons and next to the sample sheet. A test checks both.
- `CheckMark_64x64` stays: it was not one of the images to replace, and a game uses its name to know that the default resources are loaded. Its origin is not recorded.

## Consequences

- A host that named one of the removed textures after `LoadDefaultResources` no longer finds it: it registers its own.
- A published game carries no sample art.
- Cells used by the samples: arrows `arrow-right/down/left/up`, bullion `coins`, skulls `skull`, `wrench`, `backpack`, `diamond`, `gem`, `medal`, `x`, `check`, `monitor`, `save`, `sword`, `pickaxe`, `briefcase-medical`, `heart`, `droplet`, `zap`, `bone`, `crosshair`, `shield`, `refresh-ccw`, `grid-2x2`.
