# Architecture layout et responsive

## Objectif / Portee

Decrire l'etat actuel du systeme de layout responsive de MGUI : configuration, resolution des metriques, opt-in par sous-arbre, application centralisee dans le pipeline de mesure/arrangement, scaling du texte, anchors, exposition XAML, et regles d'usage. Ce document couvre l'integration du responsive avec le moteur de layout central (`MGElement`), pas le detail des algorithmes de mesure de chaque container.

## Vue d'ensemble

Le responsive layout est une preoccupation de layout, pas un transform de rendu.

Principes en vigueur :

1. `MGWindow.Scale` reste un pur transform de rendu et ne doit jamais devenir le mecanisme responsive. `MGElement.RenderTransform` (ADR-0006) appartient a la meme famille : un transform de rendu inverse par le hit-test, jamais consulte par la mesure ni l'arrangement. Simuler l'adaptation en redimensionnant les fenetres via `MGWindow.Scale` couplerait layout, input, clipping et texte a un transform de rendu — c'est un non-but explicite.
2. Quatre notions restent strictement separees : layout logique, scale global de l'UI (`UIScaleFactor`), scale du texte (`TextScaleFactor`), transforms de rendu existants.
3. Le responsive est opt-in au niveau d'une racine de sous-arbre, puis herite par les descendants. Les arbres non opt-in sont strictement inchanges (compatibilite descendante).
4. Les containers de layout existants (`MGStackPanel`, `MGDockPanel`, `MGGrid`, etc.) restent le modele de composition principal ; les anchors ne couvrent que les overlays et elements flottants.
5. Les valeurs en pixels ecrites par l'auteur sont des valeurs en espace design : quand le sous-arbre est responsive, elles sont resolues via les metriques actives.

## Types du modele responsive

Tous dans `MGUI.Core/UI/Responsive/` :

| Type | Role |
| --- | --- |
| `UIDesignResolution` | Resolution de reference d'autorat (record struct immutable, valide > 0 ; `UIDesignResolution.HD` = 1920x1080) |
| `UIResponsiveSettings` | Configuration : design resolution, `UIScaleMode`, clamps `MinUIScaleFactor`/`MaxUIScaleFactor` (defauts 0.5/4.0), `TextScaleMultiplier` (defaut 1.0), clamps `MinTextScaleFactor`/`MaxTextScaleFactor` (defauts 0.85/3.0), `UseDpiScale` (defaut false). `UIResponsiveSettings.Default` = HD |
| `UIResolvedMetrics` | Metriques resolues : `WidthRatio`, `HeightRatio`, `ViewportScaleFactor`, `DpiScaleFactor`, `UIScaleFactor`, `TextScaleFactor`, `IsDpiApplied`, `IsIdentity` |
| `UIResponsiveScaleMode` | Strategie de scale ; seule valeur actuelle : `UniformFit` |
| `UIResponsiveResolver` | `Resolve(settings, viewportSize, dpiScale)` : calcul pur et deterministe des metriques |
| `UIResponsiveMath` | Helpers de scaling : `ScaleInt` (arrondi away-from-zero), `ScaleNullableInt`, `ScaleThickness`, `ScaleSize`, `ClampPositive` |
| `ResponsiveAnchor` | Enum d'ancrage : `None`, 9 positions (`TopLeft` ... `BottomRight`), `StretchHorizontal`, `StretchVertical`, `Stretch` |

Formule de resolution (`UIResponsiveResolver.Resolve`) :

- `widthRatio` / `heightRatio` = viewport / design resolution ;
- `viewportScale` = `min(widthRatio, heightRatio)` en mode `UniformFit` ;
- multiplicateur DPI applique seulement si `UseDpiScale` (borne a >= 0.1) ;
- `UIScaleFactor` = clamp(`viewportScale * dpi`, min/max UI) ;
- `TextScaleFactor` = clamp(`UIScaleFactor * TextScaleMultiplier`, min/max texte) — le texte peut donc diverger du scale UI ;
- viewport degenere (largeur ou hauteur <= 0) => metriques identite.

## Propriete et resolution : MGDesktop

`MGDesktop` (`MGUI.Core/UI/MGDesktop.cs`) possede la configuration globale et resout les metriques depuis le viewport actif :

- `MGDesktop.ResponsiveSettings` (`UIResponsiveSettings`, defaut `UIResponsiveSettings.Default`) ;
- `MGDesktop.EffectiveDpiScale` (`float`, fourni par l'application, defaut 1.0) ;
- `MGDesktop.ResponsiveMetrics` (`UIResolvedMetrics`) + evenement `ResponsiveMetricsChanged`.

`RecalculateResponsiveMetrics` recalcule via `UIResponsiveResolver.Resolve(ResponsiveSettings, ValidScreenBounds.Size, EffectiveDpiScale)` :

- au changement de `ResponsiveSettings` ou de `EffectiveDpiScale` ;
- a chaque `MGDesktop.Update` (couvre les changements de viewport).

Quand les metriques changent effectivement, l'invalidation est globale : `RefreshTextLayouts` (rafraichit le moteur de texte) puis `InvalidateResponsiveLayouts` qui appelle `InvalidateLayoutTree` sur chaque `MGWindow` et sur l'`OverlayWindow`. Les metriques sont partagees par toutes les fenetres — il n'y a pas de variante par fenetre.

## Opt-in et application centrale : MGElement

Opt-in (`MGUI.Core/UI/MGElement.cs`, region `Responsive`) :

- `MGElement.UseResponsiveLayout` est `bool?` ; `IsResponsiveLayoutEnabled` = `UseResponsiveLayout ?? Parent?.IsResponsiveLayoutEnabled ?? false` (heritage par la chaine parent, defaut false) ;
- `MGResponsiveRoot` (`MGUI.Core/UI/Containers/MGResponsiveRoot.cs`) est la racine d'opt-in officielle : sous-classe de `MGOverlayPanel` qui pose `UseResponsiveLayout = true`, alignements stretch et `ClipToBounds = true`.

Application du `UIScaleFactor` : elle est centralisee dans `MGElement`, pas dupliquee dans chaque container. Le pipeline de mesure/layout consomme des valeurs resolues :

- `ResolvedMargin` / `ResolvedPadding` : `UIResponsiveMath.ScaleThickness` avec `ResponsiveSpacingScaleFactor`, gate par `ScaleSpacingWithResponsive` (defaut true) ;
- `ResolvedMinWidth/Height`, `ResolvedMaxWidth/Height`, `ResolvedPreferredWidth/Height` : `ResponsiveLayoutScaleFactor`, gate par `ScaleDimensionsWithResponsive` (defaut true) ;
- `ResolveExternalSpacing(Thickness)` : scaling des espacements externes fournis par un container (utilise par `MGOverlayPanel` pour les offsets d'enfants).

Les facteurs valent 1.0 hors sous-arbre responsive : `ResponsiveLayoutScaleFactor` et `ResponsiveSpacingScaleFactor` retournent `ResponsiveMetrics.UIScaleFactor` uniquement si `IsResponsiveLayoutEnabled` et le gate correspondant sont vrais.

## Scaling du texte : MGTextBlock

Le scale du texte est independant du scale UI (`MGUI.Core/UI/MGTextBlock.cs`) :

- `MGTextBlock.UseResponsiveTextScale` est `bool?` ; par defaut il suit la participation responsive du sous-arbre (`UseResponsiveTextScale ?? IsResponsiveLayoutEnabled`) ;
- quand actif, `TextScaleFactor` scale la taille de police effective (`EffectiveFontSize`, minimum 1) et le `LinePadding` effectif, donc la mesure du texte suit.

## Anchors : MGOverlayPanel

Les anchors servent au positionnement type overlay/HUD, jamais a remplacer les containers de layout.

- `MGElement.ResponsiveAnchor` (`ResponsiveAnchor`, defaut `None`) est consomme par `MGOverlayPanel` (`MGUI.Core/UI/Containers/MGOverlayPanel.cs`), donc aussi par `MGResponsiveRoot` ;
- enfant avec `None` : layout sur les bounds disponibles complets ;
- enfant ancre : mesure via `UpdateMeasurement`, puis bounds calcules par `MGOverlayPanel.CreateAnchoredBounds(availableBounds, desiredSize, anchor)` (taille bornee aux bounds disponibles ; variantes stretch remplissent l'axe correspondant) ; les offsets du container passent par `ResolveExternalSpacing`, donc sont scales en responsive.

## Exposition XAML

- `MGUI.Core/UI/XAML/Element.cs` : `UseResponsiveLayout`, `ScaleSpacingWithResponsive`, `ScaleDimensionsWithResponsive`, `ResponsiveAnchor` sur tout element ;
- `MGUI.Core/UI/XAML/Containers.cs` : type `ResponsiveRoot` (alias `RR` dans `XAMLParser`) ;
- `MGUI.Core/UI/XAML/Controls.cs` : `UseResponsiveTextScale` sur `TextBlock`.

Exemple declaratif complet : `MGUI.Samples/Features/ResponsiveLayout.xaml` (`ResponsiveLayoutSample` dans `MGUI.Samples`) — racine responsive, layouts, anchors et text scale separe.

## Regles d'usage

Adoption d'un ecran :

1. laisser intacts les ecrans qui n'ont pas besoin de responsive ;
2. envelopper le sous-arbre adaptatif dans `MGResponsiveRoot` (ou poser `UseResponsiveLayout = true` sur sa racine) ;
3. configurer `MGDesktop.ResponsiveSettings` avec une design resolution deliberee : 1920x1080 est un bon defaut, 1600x900 pour une baseline plus dense. La design resolution est l'espace de reference d'autorat, pas une taille de rendu cible — ne pas choisir une valeur artificiellement petite pour forcer l'upscale ;
4. composer la structure principale avec les containers standards (`MGStackPanel`, `MGDockPanel`, `MGGrid`) ; reserver `ResponsiveAnchor` aux badges de coin, compteurs HUD, panneaux flottants, overlays centres, widgets colles aux bords ;
5. ecrire les valeurs en unites design-space et garder des clamps min/max raisonnables pour que l'UI reste utilisable sur tres petits et tres grands ecrans ;
6. activer `UseResponsiveTextScale` sur les titres, corps de texte et labels HUD ; le laisser desactive quand une taille exacte doit etre preservee ;
7. rollout DPI : livrer avec DPI desactive, valider sur plusieurs tailles de viewport, puis activer `ResponsiveSettings.UseDpiScale` une fois que l'application dispose d'une source fiable pour `EffectiveDpiScale`.

## Guidance pour nouveaux panels

Un nouveau container participe automatiquement au responsive pour tout ce qui transite par le pipeline central : margins, padding, tailles preferees et min/max de ses enfants sont deja resolus par les proprietes `Resolved*` de `MGElement`. Regles a respecter :

- ne jamais lire `MGWindow.Scale` ni les metriques de rendu pour adapter le layout ;
- pour un espacement possede par le panel lui-meme (equivalent de `MGStackPanel.Spacing`), le scaling est desormais automatique sous le meme gate que `ResolvedMargin`/`ResolvedPadding` (`ScaleSpacingWithResponsive`, defaut `true`) : les cinq containers `MGStackPanel.Spacing`, `MGGrid.RowSpacing`/`ColumnSpacing`/`GridLineMargin`, `MGUniformGrid.RowSpacing`/`ColumnSpacing`/`GridLineMargin`, `MGWrapPanel.Spacing` et `VirtualizingWrapPanel.Spacing` exposent des membres internes `Resolved*` (pattern des `Resolved*` de `MGElement`) calcules via `MGElement.ResolveOwnedSpacing`/`ResolveOwnedGridLineMargin`, qui appliquent `ResponsiveSpacingScaleFactor` avec `UIResponsiveMath.ScaleSpacing`/`ScaleGridLineMargin` ; un espacement non-nul garde au moins 1 pixel apres scaling (floor), et le `GridLineMargin` de chaque axe est plafonne pour garantir au moins 1 pixel de gouttiere visible quand une gridline est visible en espace design (les fills derives restent clampes a >= 0). Un nouveau panel qui introduit un espacement propre doit suivre le meme pattern plutot que de consommer la valeur brute ;
- pour des offsets externes appliques aux enfants, passer par `MGElement.ResolveExternalSpacing` comme le fait `MGOverlayPanel` ;
- eviter toute arithmetique en pixels bruts hors du pipeline de mesure/arrangement : elle ne sera pas resolue par les metriques.

Tests du resolveur et des anchors : `MGUI.Tests/Architecture/ResponsiveMetricsResolverTests.cs`. Tests de regression layout sous scale (containers, texte, viewports extremes, non-regression opt-in) : `MGUI.Tests/Architecture/ResponsiveLayoutRegressionTests.cs` et `MGUI.Tests/Architecture/ResponsiveTextAndViewportRegressionTests.cs`.

## Mise en page entre l'update et le dessin

Une fenetre n'est mise en page que dans son update. Un hote qui change des elements apres `MGDesktop.Update()` (un ecran de jeu qui pose ses elements depuis son etat a chaque image) appelle `MGDesktop.ValidateLayout()` avant `MGDesktop.Draw` : les fenetres invalidees (fenetre d'overlay, fenetres racines, leurs fenetres modales et imbriquees) sont mises en page tout de suite, sans entree ni animation, et le dessin montre l'etat de l'image. L'update suivant les trouve valides et ne refait rien ; il recalcule le survol comme apres sa propre mise en page. Sans changement, l'appel n'alloue rien (ADR-0043, tests `MGUI.Tests/Architecture/DesktopValidateLayoutTests.cs`). Le survol est teste sur les rectangles qu'ecrit l'update des elements, apres la mise en page : l'update qui suit une mise en page refait donc ce test, et un element deplace sous une souris immobile est survole sans attendre un mouvement (ADR-0044, tests `MGUI.Tests/Architecture/WindowHoverAfterLayoutTests.cs`).

## Decalage d'un enfant deja mis en page

Un enfant de `MGStackPanel` dont la mise en page est valide et dont la nouvelle place garde sa taille est **decale** (ses rectangles et ceux de son
contenu sont translates, comme pour une fenetre deplacee) au lieu d'etre arrange de nouveau. Le decalage n'a lieu que si tout le sous-arbre est
d'un type de la liste prouvee (`MGElement.IsShiftSafe`), si le bureau n'utilise aucune transition de mise en page et si aucun element n'a d'abonne
`OnLayoutUpdated` autre que lui-meme ; sinon le calcul complet reste. `OnLayoutUpdated` n'est pas leve, `OnLayoutBoundsChanged` l'est. Un nouveau
type d'element s'ajoute a la liste avec un test d'equivalence dans `MGUI.Tests/Architecture/StackPanelShiftTests` (ADR-0063). Une `MGGrid` n'est pas dans
la liste : les largeurs de ses colonnes suivent les mesures de chaque arrangement.

Sous une hauteur illimitee (au moins 1 000 000, celle qu'un `MGScrollViewer` offre a son contenu), une mesure est gardee quand seule cette hauteur
change : meme largeur, hauteur demandee sous ce seuil, sous-arbre fait des seuls types ci-dessus, aucune transition de mise en page. Sous une
hauteur bornee la mesure reste complete.

## Image du bureau sans allocation

Apres une image de chauffe, `MGDesktop.Update()` et `MGDesktop.Draw(IUIDrawTransaction)` n'allouent rien pour un bureau fait de fenetres (`MGWindow` avec ou sans barre de titre, `MGBorder`, `MGResizeGrip`, bouton de fermeture au repos ou survole) dont le contenu est fait de `MGStackPanel`, `MGDockPanel`, `MGGrid`, `MGTextBlock` et `MGSlider`, et pour un `MGDockHost` a un seul groupe d'onglets :

- au repos, souris hors de la fenetre, immobile ou en mouvement au-dessus d'elle ;
- pendant le glissement d'un slider dont le texte de valeur ne change pas ;
- apres un changement de texte d'un `MGTextBlock` a chaque image par `SetText(ReadOnlySpan<char>)`, mesure et arrangement compris, dans un `MGStackPanel`, un `MGDockPanel` ou un `MGGrid` dont les cellules ne changent pas de bornes.

Regles a suivre dans un controle pour garder ce resultat :

- ne pas s'abonner a ses propres evenements d'`Update` ou de `Draw` : un abonne fait creer les arguments de l'evenement a chaque image. Redefinir les methodes internes `BeginUpdateInternal`, `BeginUpdateContentsInternal`, `EndUpdateContentsInternal`, `EndUpdateInternal` ou `EndingDrawInternal` de `MGElement`, appelees juste avant l'evenement correspondant ;
- un `DrawContents` redefini dessine ses enfants directement, sans `foreach (GetChildren())` (l'iterateur alloue). `MGSingleContentHost` et `MGMultiContentHost` le font deja pour tout type qui ne redefinit pas `GetChildren` ; un type qui le redefinit garde la boucle sur `GetChildren` ;
- pas de LINQ, de liste ou de dictionnaire temporaire dans la mesure, l'arrangement ou le dessin ; l'ordre des fenetres passe par `MGDesktop.FillUpdateOrder` et `FillDrawOrder`.

Ce qui alloue encore, mesure :

- une `MGGrid` avec une selection de mode `Row`, `Column` ou `Cell` (iterateur a chaque `Draw`), et une grille dont les cellules changent de bornes (dictionnaire des bornes recree) ;
- un `MGDockHost` avec separations, panneaux masques ou apercu de depot (`MGDockSplitContainer`, `MGDockAutoHideStrip`, `MGDockAutoHideDrawer`, `MGDockPreviewOverlay`) ; apres un changement de texte, 32 octets par image dans `MGDockTabGroup` ; Ctrl+Tab (lecture des modificateurs dans `KeyboardTracker`) ;
- une fenetre en `SizeToContent` redimensionnee a chaque image : 488 a 1422 octets par `Draw` (chaque element garde 8 definitions de clip recentes) ;
- `MGTextBox` et `MGGridColorPicker` : un nom de clip neuf a chaque dessin ;
- un abonne a un evenement d'`Update` ou de `Draw` d'un element (arguments crees a chaque image) ;
- les autres familles de controles (listes, arbres, onglets, menus, defilement, saisie) : non mesurees.

Un enfant qui ajoute ou retire des enfants de son parent pendant son propre `Draw` ne fait plus lever d'exception par le parcours : le parcours continue a l'indice suivant de la collection modifiee.

Tests : `MGUI.Tests/Architecture/DesktopFrameAllocationMeasurements.cs`, `DesktopFrameZeroAllocationTests.cs`, `DesktopFrameLayoutTextTests.cs` (zero), `DesktopFrameCharacterisationTests.cs` (journal ordonne des appels de dessin), `ContentHostDrawContentsTests.cs`. Le cout des clips d'un backend reel est traite a part (ADR-0027).

## Limites connues

- Les metriques sont resolues depuis le viewport du desktop (`ValidScreenBounds`), pas par fenetre.
- Les dimensions possedees par les containers restent en pixels bruts (non scalees) : `MGUniformGrid.CellSize`, `HeaderRowHeight`/`HeaderColumnWidth`, `VirtualizingWrapPanel.ItemWidth`/`ItemHeight`, les `GridLength` en pixels de `MGGrid` ainsi que les `Min`/`MaxWidth`/`Height` des `RowDefinition`/`ColumnDefinition`. Voir `Docs/Tasks/layout-tasks.md` pour le suivi de cette limite.
- Les controles qui font de l'arithmetique en pixels bruts hors du pipeline central necessitent une adoption incrementale.
- Le DPI est opt-in et desactive par defaut.
- Une seule strategie de scale existe (`UniformFit`).

## Reste a faire

Voir `Docs/Tasks/layout-tasks.md`.
