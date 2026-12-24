# Tâches : un espace qui déborde à un retour à la ligne automatique n'ouvre plus la ligne suivante

## Objectif

Dans un texte coupé automatiquement, un espace placé avant un mot peut passer en tête de la ligne suivante et y être dessiné : la ligne commence alors décalée d'un espace. Les moteurs modernes ne dessinent pas l'espace d'une coupure automatique (TextMeshPro le laisse pendre en fin de ligne, le serveur de texte de Godot le retire). Ce plan aligne MGUI sur ce comportement.

Décision : ADR-0051 (`Proposed`).

## Décisions de l'auteur (2026-12-23)

- D1. Correction approuvée et lancée par l'auteur (« recommandation OK. corrige MGUI »).
- D2. Branche `fix/wrapped-space-at-line-head` depuis `develop` (`284a466b`). Ni push, ni merge sur `develop`.
- D3. Journal figé `TextBoxCaretGeometryFrozen` recapturé (« recommandations OK », point ouvert 1).
- D4. L'exigence d'une ligne d'un seul espace ignorée dans le corpus du curseur est gardée ; un scénario fait seulement d'espaces est ajouté pour la couvrir (« recommandations OK », point ouvert 2).

## État des lieux (`284a466b`)

- Trois mises en page coupent le texte et doivent donner les mêmes lignes (tests différentiels `PlainTextDifferentialTests`, `FormattedTextLayoutTests`, `OriginalIndexTableTests`) : `MGTextLine.ParseLines` (`MGUI.Core/UI/Text/MGTextLine.cs`, la référence), `PlainTextLayout` (texte sans balise) et `FormattedTextLayout` (texte à balises, le cas de `MGTextBox`).
- Les délimiteurs de mots sont l'espace et le tiret, chacun un mot à lui seul (`SplitAndKeepDelimiters`, `MGTextLine.cs:139` ; `GetWordLength` des deux mises en page). La tabulation n'est pas un délimiteur : elle fait partie du mot qui la contient.
- Cause : quand la largeur projetée de la ligne avec l'espace dépasse la largeur disponible (`MGTextLine.cs:444`), la ligne est fermée avant l'espace (`:464`), puis l'espace, qui tient seul sur une ligne (`:471`), est mis en tête de la ligne suivante (`:473`). Si le mot suivant tient avec lui, la ligne suivante commence par cet espace. Même code dans `PlainTextLayout.cs:230-253` et `FormattedTextLayout.cs:321-344`.
- Seule une ligne faite d'un seul espace est retirée, et seulement avec `IgnoreEmptySpaceLines` (`MGTextLine.cs:336`, `PlainTextLayout.cs:394`, `FormattedTextLayout.cs:603`) ; son index reste consommé.
- Consommateurs des lignes : le dessin de `MGTextBlock` (trois chemins, alignement par la largeur de ligne), `TextRenderInfo` (géométrie du curseur et de la sélection de `MGTextBox`, table des index d'origine, ADR-0037), `MaxVisibleCharacters` et `TextProgress` (comptent les caractères des morceaux dessinés, ADR-0052). `[space=n]` est un run image, pas un espace.
- Journal figé : `TextBoxCaretGeometryFrozen` contient des scénarios de texte à espaces coupé à plusieurs largeurs.

## Tâches

Une tâche à la fois, un commit par tâche, plan mis à jour dans le même commit.

### ✅ T0. ADR-0051 et ce plan

Fin : ADR-0051 écrite et indexée, ce plan écrit.

### ✅ T1. Tests et correction des trois mises en page

Tests d'abord, constatés en échec avant la correction : texte coupé sur un espace, deuxième ligne qui commence à x = 0 ; largeur de ligne sans l'espace qui pend ; plusieurs espaces à la coupure ; tabulation ; saut de ligne explicite et espaces de tête d'un paragraphe ; espaces internes ; `MaxVisibleCharacters` à travers la coupure ; `[space=n]` ; les trois mises en page.

Correction : à une coupure automatique, un espace qui ne tient plus sur une ligne qui a déjà un contenu autre que des espaces reste en fin de cette ligne (il « pend »), ne compte pas dans sa largeur, et la ligne est fermée avant le mot suivant.

Fin : tests verts ; tests différentiels verts ; chaque changement d'un journal figé expliqué (arrêt et rapport avant de le modifier) ; build `MGUI.sln`.

Fait : `MGUI.Tests/Text/WrappedSpaceTests.cs` (24 cas, 22 en échec avant la correction, 24 verts après) ; correction dans `MGTextLine.cs`, `PlainTextLayout.cs` et `FormattedTextLayout.cs` ; tests différentiels et table des index d'origine verts (les trois mises en page donnent les mêmes lignes). Attente écrite de `TextBlockRenderingCorpusTests.WrappedSentence` mise à jour : la deuxième ligne attendue, « ` jumps over the ` », était le défaut ; les lignes sont maintenant « `The quick brown fox ` », « `jumps over the lazy ` », « `dog while the ` », « `sleepy cat watches.` » (largeur et hauteur mesurées inchangées).

Journal figé `TextBoxCaretGeometryFrozen` recapturé (D3) : 50 des 376 entrées changent, en deux groupes.

- 45 entrées dont une ligne coupée commençait par un espace (ou dont une ligne d'un seul espace était ignorée) : l'espace pend maintenant en fin de ligne précédente, aucune ligne coupée ne commence par un espace, et les lignes suivantes se réorganisent (parfois une de moins). `plainblock-sweep-spaces-108` (default, fractional) ; `plainblock-sweep-spaces-44` (default, fractional) ; `plainblock-sweep-spaces-76` (default, fractional) ; `plainblock-wrap-hyphens-60` (fractional) ; `plainblock-wrap-sentence-60` (default) ; `plainblock-wrap-spaces-140` (default) ; `richtextbox-highlighter-sentence-wrap-95` (default, fractional) ; `richtextbox-selection-sentence-wrap-95` (default, fractional) ; `richtextbox-styled-right-sentence-95` (default, fractional) ; `richtextbox-styled-selection-sentence-wrap-95` (default, fractional) ; `richtextbox-styled-sentence-wrap-95` (default, fractional) ; `textbox-selection-sentence-95` (default, fractional) ; `textbox-sweep-sentence-116` (fractional) ; `textbox-sweep-sentence-124` (default) ; `textbox-sweep-sentence-44` (fractional) ; `textbox-sweep-sentence-68` (default) ; `textbox-sweep-sentence-76` (fractional) ; `textbox-sweep-sentence-92` (fractional) ; `textbox-sweep-spaces-100` (default) ; `textbox-sweep-spaces-108` (default, fractional) ; `textbox-sweep-spaces-44` (default, fractional) ; `textbox-sweep-spaces-52` (default, fractional) ; `textbox-sweep-spaces-68` (default) ; `textbox-sweep-spaces-76` (default, fractional) ; `textbox-sweep-spaces-84` (fractional) ; `textbox-wrap-escapes-60` (default, fractional) ; `textbox-wrap-hyphens-60` (fractional) ; `textbox-wrap-sentence-60` (default) ; `textbox-wrap-sentence-95` (default, fractional) ; `textbox-wrap-spaces-140` (default).
- 5 entrées où seule la hauteur du bloc change, donc sa position verticale : mêmes lignes, mêmes caractères, mêmes positions horizontales. La hauteur vient d'une mesure à une autre largeur (environ 60 px, déduit en simulant la coupure), où un espace ouvrait une ligne. `textbox-wrap-spaces-60`, `textbox-sweep-spaces-60`, `plainblock-wrap-spaces-60`, `plainblock-sweep-spaces-60` (default) ; `textbox-sweep-sentence-84` (fractional).

Scénarios ajoutés (D4) : `textbox-sweep-leading-spaces-{44..132}` (24 entrées), un paragraphe de 67 espaces suivi d'un mot plus large qu'une ligne. Ses lignes ne sont faites que d'espaces, donc rien n'y pend ; une ligne d'un seul espace ignorée est constatée dans la capture aux largeurs 44, 68 et 116 (moteur fractionnaire, celui que lit `TheCorpus_CoversTheCasesThatTheGeometryHasQuirksFor`, qui compte 3 lignes ignorées).

### ✅ T2. Documentation et validation complète

Fin : `Docs/text-architecture.md` décrit la coupure sur un espace ; build `MGUI.sln` ; `MGUI.Tests` complet vert, selon les règles de test (ADR-0049).

Fait : section « Coupure des lignes (MGTextBlock) » dans `Docs/text-architecture.md`. Build `MGUI.sln` : 0 erreur. `MGUI.Tests` complet, par groupes de namespace sous le watchdog, un à la fois, sous le verrou de test partagé : 5462 réussis, 0 échec, aucun testhost arrêté.

## Points ouverts

Aucun. Les deux points de T1 (journal figé, couverture d'une ligne d'un seul espace ignorée) ont été tranchés par l'auteur le 2026-12-23 (D3, D4).
