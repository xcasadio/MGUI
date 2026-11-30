# ADR-0040: A video element exposes the video it plays

- **Status**: Accepted
- **Date**: 2026-11-30
- **Source**: this chantier: branch `chantier/video-accessor` from `develop` at `2f9773d0`, requested by CasaEngine (its plan "video sound", task T2.1b).

## Context

- ADR-0039 makes the host the owner of everything about a video except the image: decoding, pixels, sound and the clock. A host that plays a sound with the video
  stops it when it receives `Ended` or `Skipped`.
- `MGVideo` keeps the `IUIVideo` that the host created in a private field. A host that holds only the element (a screen built from a document holds `MGVideo` elements, not the
  objects its asset provider created) cannot reach its own video again: it cannot stop the sound of a video it skipped, nor set the volume of a video that is playing.
- The element already decides the video's lifetime: it creates it when `SourceName` resolves, disposes it when `SourceName` changes and in `Dispose`.

## Decision

- `MGVideo` gains `public IUIVideo Video`, the video the element currently plays, or null when none is resolved: no source, a name the host does not know, a source
  changed to nothing, or an element that was disposed.
- The accessor is read-only and does not change ownership. The element still advances the video and disposes it, and a source change replaces the instance, so a host
  reads the property each time and does not keep the reference.
- Nothing else changes: `IUIVideo`, `IUIAssetProvider`, the XAML tag and the behaviour of `Skip`, `Restart` and `Ended` are as in ADR-0039.

## Consequences

- A host can narrow the value to its own type (`mgVideo.Video as HostVideo`) to reach what the interface does not carry, such as a sound volume or a stop.
- A host must not dispose the returned video: the element does, and a second disposal is the host's to survive.
- The reference is not stable: it changes when the source changes. A host that cached it would act on a disposed video.
- The change is additive: a host that never reads the property is unaffected.
