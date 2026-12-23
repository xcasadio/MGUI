# Tâches : nombre entier de caractères dessinés et espace fixe de `MGTextBlock`

## Objectif

Un hôte (la boîte de dialogue de CasaEngine) révèle un texte caractère par caractère, avec des vitesses et des pauses qui lui sont propres. Il lui faut :

- une limite **entière** de caractères dessinés par `MGTextBlock`, sans changer la mise en page (le modèle de `TMP_Text.maxVisibleCharacters` et de `RichTextLabel.visible_characters`) ;
- une balise `[space=n]` d'espace horizontal fixe (le modèle de `<space>` de TextMeshPro).

Décision : ADR-0047 (`Proposed`).

## Décisions de l'auteur (2026-12-23)

- D1. Limite de caractères visibles dans `MGTextBlock`, par ce plan (point Q1 (a) du changement CasaEngine `add-world-anchored-dialogue-and-screen-input-policy`).
- D2. Balise `[space=n]` dans le même plan (point Q2 (a)).
- D3. Branche `feature/text-visible-characters`, partie du commit épinglé par CasaEngine `fc6d7128`. Ni push, ni merge sur `develop` ni sur `master`.

## État des lieux (`fc6d7128`)

- `MGTextBlock.DrawSelf` calcule `RemainingCharacters = TextProgress.HasValue ? (int)(TextProgress.Value * NumCharacters) : NumCharacters` (`MGUI.Core/UI/MGTextBlock.cs:2046`), puis le chemin du texte simple (`DrawPlainLines`), du texte formaté (`DrawFormattedLines`) ou des lignes publiques coupe le dessin quand `TextProgress.HasValue` et que le compte est épuisé. Les lignes mesurées ne changent pas.
- `NumCharacters` compte les caractères des runs de texte (`FormattedTextRuns.TextLength`, `:1460`) : ni balises, ni retours à la ligne, ni images.
- Les balises sont lues par `FormattedTextScanner` et par la chaîne historique `FTTokenizer` / `FTParser` / `MGTextRun.ParseRuns` ; `FormattedTextRunsTests` vérifie qu'elles donnent les mêmes runs.
- Une image est un run `ScannedRunKind.Image` (scanner) ou `MGTextRunImage` (historique) ; `MGResources.TryGetTexture(null)` rend faux (`MGResources.cs:209-213`), donc une image sans texture ne dessine rien.

## Tâches

Une tâche à la fois, un commit par tâche, plan mis à jour dans le même commit.

### ✅ T0. ADR-0047 et ce plan

Fin : ADR-0047 écrite et indexée, ce plan écrit.

### ✅ T1. `MGTextBlock.MaxVisibleCharacters`

Propriété `int?` (null par défaut) ; `DrawSelf` prend le plus petit des deux comptes et passe aux trois chemins de dessin un booléen « dessin limité » à la place de `TextProgress.HasValue`. Notification de propriété, aucune invalidation de mise en page.

Fin : tests dans `MGUI.Tests` (texte simple et formaté) : n caractères exactement, positions des caractères dessinés identiques pour toute limite, `null` = tout, limite négative = rien, plus petit des deux avec `TextProgress`, aucune remise en page ; build de `MGUI.sln` et tests verts.

Fait : `MGUI.Tests/Text/TextBlockMaxVisibleCharactersTests.cs` (11 cas, texte simple et formaté, chemin courant et chemin historique). Build `MGUI.sln` : 0 erreur ; `MGUI.Tests` : 5390 réussis, 0 échec.

### ✅ T2. Balise `[space=n]`

Scanner : type `space` suivi de `=`, valeur de 1 à 4 chiffres sans zéro initial, ajoutée comme image sans texture ni hauteur. Chaîne historique : jetons `SpaceOpenTagType` et `SpaceValue` (en fin d'énumération), action `FTActionType.Space`, run `MGTextRunImage(null, n, 0, …)`, reconnaissance dans `IsWellFormedTag`.

Fin : tests : mêmes runs dans les deux chaînes pour des textes avec `[space=n]` valides et invalides ; largeur mesurée augmentée de n ; aucun caractère compté ; build et tests verts.

Fait : `MGUI.Tests/Text/FormattedTextSpaceTagTests.cs` (13 cas) et 24 textes `[space=…]`, valides et invalides, ajoutés au corpus de `FormattedTextCorpus`, que la comparaison des deux chaînes parcourt. Les tests de T1 lisent désormais les textes à balises dans un bloc formaté (`FormattedTextHarness`) : le bloc de `PlainTextDifferentialTests.Fixture` n'interprète pas les balises. Build `MGUI.sln` : 0 erreur ; `MGUI.Tests` : 5402 réussis, 0 échec.

### ✅ T3. Corrections de la revue du changement CasaEngine

Constats de la revue indépendante du changement CasaEngine : avec `MaxVisibleCharacters = 0`, une image avant le premier caractère était dessinée ; une limite égale au nombre de caractères ne dessinait pas l'image après le dernier, contrairement à `null` ; le chemin historique (boucle sur `Lines`) construisait une sous-chaîne à chaque dessin d'un run coupé.

Fait : `DrawSelf` ne dessine rien quand `MaxVisibleCharacters` vaut 0 ou moins sur un texte qui a des caractères ; une limite qui couvre tous les caractères ne limite plus le dessin ; le run coupé du chemin historique est mesuré et dessiné depuis une tranche (`ReadOnlySpan<char>`), un run entier garde les surcharges `string`. `TextProgress` garde son comportement (journal figé de `TextRevealDifferentialTests` inchangé). Tests : `TextBlockMaxVisibleCharactersTests` (5 cas ajoutés, en échec avant, verts après). Build `MGUI.sln` et `MGUI.Tests` verts. ADR-0047 précisée.

## Points ouverts

Aucun.
