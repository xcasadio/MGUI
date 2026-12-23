# ADR-0048: An animation document is written from element names, with no live element

- **Status**: Accepted
- **Date**: 2026-12-23
- **Source**: CasaEngine OpenSpec change `add-ui-animation-document-writer`, design decision 1, approved by the author on 2026-12-23

## Context

- `UIAnimationSerializer.Serialize(UIAnimation, Func<MGElement, string>)` writes the `element` of a node from its `Owner`, a live `MGElement`.
- `UIAnimation.PresetOwner`, which sets that owner on a stopped tree, is internal and needs an element, so a window and a desktop.
- A tool that generates a screen has no window. It could build the tree with the public animation types, but not write which element a node targets.

## Decision

- `UIAnimationSerializer.Serialize(UIAnimation, IReadOnlyDictionary<UIAnimation, string>)` writes the same document, the caller naming the
  element of each node. A node that is not in the dictionary has no `element`, so it targets the element of its parent.
- Both overloads share one private traversal, so the JSON and the checks of the first overload are the same.
- The overload refuses a blank name, a node with a preset owner, and a key that is not a node of the tree. It also reads
  each leaf back with the code of `Deserialize`, so a value type the target does not hold or an invalid track is refused when written.
  The first overload keeps its behaviour: it writes such a leaf, and the read refuses it.
- Rejected:
  - a public write of the DTOs: the caller would format the values and the easing names itself, without the checks;
  - a public `UIAnimation.ElementName`: a second source of truth, next to `Owner`, for the element a node targets;
  - a public `PresetOwner`: it still needs a live element.

## Consequences

- A tool writes an animation document with the code that reads it back, and no hand-written JSON.
- The format, its version and `Deserialize` do not change.
- A name the target screen does not declare is only seen when the document is read, as for any document.
- A call that passes a literal `null` as second argument is now ambiguous and needs a cast.
