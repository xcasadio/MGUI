# ADR-0055: Up and Down do not pass over an element in line

- **Status**: Accepted
- **Date**: 2026-12-25
- **Source**: this chantier: author report on the engine Inspector (arrows jump over check boxes), and the author's approval of the rule, samples included.

## Context

`MGDesktop.FindDirectionalNavigationTarget` takes, among the candidates whose centre lies in the direction asked, the one whose centre
is the nearest. An element much narrower than its neighbours has its centre far to the side, so a wider element further down wins and
the narrow one is jumped over: a 16 px check box in a column of wide Inspector editors was not reached.

## Decision

The choice by distance between centres is kept. Going up or down only, when an element lies entirely between the current element and
the one chosen, and its width overlaps the current element's, the nearest such element is taken instead (the smallest gap, then the
nearest centre across). Left and Right, Tab and controls that handle the arrows themselves are unchanged.

## Consequences

- A column of controls of different widths is walked row by row, down and up.
- A move changes only when an element was being jumped over. Example, `MGUI.Samples/Controls/Button.xaml`: from the 42 x 42 button, Down
  went to the small button further down, over the 500 x 44 button between them; it now goes to that button. The `GridColorPicker`,
  `ProgressButton`, `RadioButton`, `FocusInputReview` and `Compendium` samples change for the same reason.
- An element between that does not overlap the current one horizontally can still be jumped over. In particular, in a row of several
  fields, going up or down from the second or third one (Y, Z) with a gamepad can jump over a check box, which is in line with the first.
- Nothing scrolls a list or an `MGScrollViewer` differently: only the choice of the focused element changed.
