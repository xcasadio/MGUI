# ADR-0065: The built-in font family is `Sans`, shipped as Liberation Sans

- **Status**: Accepted
- **Date**: 2026-12-31
- **Source**: CasaEngine OpenSpec change `replace-microsoft-fonts`, decision of the author

## Context

MGUI tracked the four Arial files of Microsoft / Monotype and built its 39 `.spritefont` descriptions from the Arial installed on the machine that compiled. The repository held no permission to redistribute them. The only built-in family was named `Arial`.

## Decision

- MGUI ships Liberation Sans 2.1.5 (SIL Open Font License 1.1), unmodified, from <https://github.com/liberationfonts/liberation-fonts> (release archive `liberation-fonts-ttf-2.1.5.tar.gz`, SHA-256 `7191c669bf38899f73a2094ed00f7b800553364f90e2637010a69c0e268f25d0`). Its license text is `Content/Fonts/ttf/LiberationSans.txt`, copied with the fonts.
- The built-in family is named `Sans`, a name that does not depend on the chosen font and does not use the reserved name "Liberation" for the converted bitmap fonts. No `Arial` alias is kept.
- Each `.spritefont` names a `.ttf` of the repository, so the build does not depend on installed fonts.
- A test refuses a shipped font without its license text next to it, or whose `name` table gives Microsoft or Monotype as the manufacturer. Liberation Sans names Ascender Corporation.

## Consequences

- **Breaking** for code that asks for the family `Arial` by name. A XAML screen that names it falls back to the default family without an error.
- Characters that Arial had and Liberation Sans does not: the Arabic, Armenian and other scripts and symbol blocks, 1109 code points for the normal and bold faces and 414 for the italic faces. Arabic (U+0600-U+06FF) is lost entirely. Nothing between U+0020 and U+024F, the range of the converted fonts, is lost. Hebrew, Greek and Cyrillic remain (Greek 127 of the 135 code points of the block that Tahoma had).
- Text widths change slightly; each game checks its screens.
- The license check is only as good as its manufacturer list; a font of another origin needs its own review.
