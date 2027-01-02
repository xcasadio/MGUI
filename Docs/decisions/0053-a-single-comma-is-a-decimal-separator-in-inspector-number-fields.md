# ADR-0053: A single comma is a decimal separator in inspector number fields

- **Status**: Accepted
- **Date**: 2026-12-25
- **Source**: this chantier: request of the author of the host engine (the Speed field of its debug menu)

## Context

`InspectorNumberEditor<T>` and `InspectorVectorEditor<T>` parse with the invariant culture and `NumberStyles.AllowThousands`: typing `0,25` in a `float` field gave 25. A vector has one field per axis, so a comma never separates two components; no inspector editor reads several values from one text.

## Decision

In the number fields of a fractional type (`float`, `double`, `decimal`, `Half`) and in the axis fields of a vector, a text with exactly one comma and no point is read with the comma as the decimal separator. Values are still shown with a point. Integer fields are unchanged.

## Consequences

- `1,234` typed in a fractional field is now 1.234, not 1234. `1,234.5` and `1,234,567` keep their thousands separators.
- `MGNumericUpDown` and the color field have their own parsing and are not concerned.
- Since 2027-01-02, an integer field refuses every comma: it reads neither `1,5` as 15 nor `1,500` as 1500. A fractional field and a vector axis also refuse a comma that does not separate groups of three digits, once the single decimal comma is read (`1,5,5`). All of them read through `InspectorNumberEditor<T>.TryRead`, which a host editor assembly reuses for its own number fields.
