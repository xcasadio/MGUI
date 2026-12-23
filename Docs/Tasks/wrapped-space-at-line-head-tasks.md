# Tâches : un espace qui déborde à un retour à la ligne automatique n'ouvre plus la ligne suivante

## Objectif

Dans un texte coupé automatiquement, un espace placé avant un mot peut passer en tête de la ligne suivante et y être dessiné : la ligne commence alors décalée d'un espace. Les moteurs modernes ne dessinent pas l'espace d'une coupure automatique (TextMeshPro le laisse pendre en fin de ligne, le serveur de texte de Godot le retire). Ce plan aligne MGUI sur ce comportement.

Décision : ADR-0051 (`Proposed`).

## Décisions de l'auteur (2026-12-23)

- D1. Correction approuvée et lancée par l'auteur (« recommandation OK. corrige MGUI »).
- D2. Branche `fix/wrapped-space-at-line-head` depuis `develop` (`284a466b`). Ni push, ni merge sur `develop`.

## État des lieux (`284a466b`)

- Trois mises en page coupent le texte et doivent donner les mêmes lignes (tests différentiels `PlainTextDifferentialTests`, `FormattedTextLayoutTests`, `OriginalIndexTableTests`) : `MGTextLine.ParseLines` (`MGUI.Core/UI/Text/MGTextLine.cs`, la référence), `PlainTextLayout` (texte sans balise) et `FormattedTextLayout` (texte à balises, le cas de `MGTextBox`).
- Les délimiteurs de mots sont l'espace et le tiret, chacun un mot à lui seul (`SplitAndKeepDelimiters`, `MGTextLine.cs:139` ; `GetWordLength` des deux mises en page). La tabulation n'est pas un délimiteur : elle fait partie du mot qui la contient.
- Cause : quand la largeur projetée de la ligne avec l'espace dépasse la largeur disponible (`MGTextLine.cs:444`), la ligne est fermée avant l'espace (`:464`), puis l'espace, qui tient seul sur une ligne (`:471`), est mis en tête de la ligne suivante (`:473`). Si le mot suivant tient avec lui, la ligne suivante commence par cet espace. Même code dans `PlainTextLayout.cs:230-253` et `FormattedTextLayout.cs:321-344`.
- Seule une ligne faite d'un seul espace est retirée, et seulement avec `IgnoreEmptySpaceLines` (`MGTextLine.cs:336`, `PlainTextLayout.cs:394`, `FormattedTextLayout.cs:603`) ; son index reste consommé.
- Consommateurs des lignes : le dessin de `MGTextBlock` (trois chemins, alignement par la largeur de ligne), `TextRenderInfo` (géométrie du curseur et de la sélection de `MGTextBox`, table des index d'origine, ADR-0037), `MaxVisibleCharacters` et `TextProgress` (comptent les caractères des morceaux dessinés, ADR-0050). `[space=n]` est un run image, pas un espace.
- Journal figé : `TextBoxCaretGeometryFrozen` contient des scénarios de texte à espaces coupé à plusieurs largeurs.

## Tâches

Une tâche à la fois, un commit par tâche, plan mis à jour dans le même commit.

### ✅ T0. ADR-0051 et ce plan

Fin : ADR-0051 écrite et indexée, ce plan écrit.

### ⏳ T1. Tests et correction des trois mises en page

Tests d'abord, constatés en échec avant la correction : texte coupé sur un espace, deuxième ligne qui commence à x = 0 ; largeur de ligne sans l'espace qui pend ; plusieurs espaces à la coupure ; tabulation ; saut de ligne explicite et espaces de tête d'un paragraphe ; espaces internes ; `MaxVisibleCharacters` à travers la coupure ; `[space=n]` ; les trois mises en page.

Correction : à une coupure automatique, un espace qui ne tient plus sur une ligne qui a déjà un contenu autre que des espaces reste en fin de cette ligne (il « pend »), ne compte pas dans sa largeur, et la ligne est fermée avant le mot suivant.

Fin : tests verts ; tests différentiels verts ; chaque changement d'un journal figé expliqué (arrêt et rapport avant de le modifier) ; build `MGUI.sln`.

### ⏳ T2. Documentation et validation complète

Fin : `Docs/text-architecture.md` décrit la coupure sur un espace ; build `MGUI.sln` ; `MGUI.Tests` complet vert, selon les règles de test (ADR-0049).

## Points ouverts

Aucun.
