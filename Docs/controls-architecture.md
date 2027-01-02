# Architecture des controles composites

## Objectif et portee

Ce document decrit l'etat ACTUEL des controles composites majeurs de MGUI.Core : `MGPropertyGrid`, l'Inspector (`MGInspector`), le systeme de graphe a noeuds (`MGGraphView`), le ColorPicker avance, le systeme de docking, et les contrats notables de `MGNumericUpDown`, `MGWrapPanel` et `MGCanvas`.

Guides d'utilisation associes :
- graphe : `Docs/graph-view-v1-guide.md`
- color picker : `Docs/mgui_colorpicker_usage_guide.md`

## Vue d'ensemble

Principes communs a tous ces controles :

- **Lookless** : la structure visuelle vient de templates enregistres dans `MGUI.Core/UI/Styling/MGControlTemplateCatalog.cs` (parts nommees `PART_*`), le chrome (couleurs, paddings) vient de classes de settings sur `MGTheme` (`MGUI.Core/UI/MGTheme.cs`). Les controles ne dessinent pas leur chrome dans `DrawSelf`.
- **Separation modele / UI** : la logique pure (documents, descriptors, moteurs de layout, modeles numeriques) vit dans des classes sans dependance au rendu, testables sans MonoGame.
- **MGUI.Core reste generique** : pas de logique metier (compilation de graphe, materiaux, dialogues — cela appartient a l'application hote, ex. CasaEngine), pas d'acces filesystem (l'hote fournit les hooks), et pas de token MonoGame interdit par les garde-fous d'architecture (d'ou `GraphValueType.Texture` et non `Texture2D`).

## PropertyGrid

Controle : `MGUI.Core/UI/MGPropertyGrid.cs` (`MGPropertyGrid`, `MGSingleContentHost`). Couche non-UI : `MGUI.Core/UI/PropertyGrid/` (`MGPropertyGridDescriptor`, `MGPropertyGridEditorKind`, `MGPropertyGridDescriptorCache`, `MGPropertyGridCategoryModel`, `PropertyGridColorAdapter`).

### Descriptors et editeurs

- `MGPropertyGridDescriptor` : name / display name / category / property type / editor kind / getter / setter / read-only. Independant de l'UI. `CategoryAttribute` et `DisplayNameAttribute` sont honores ; categorie de repli `Misc`.
- Cache de descriptors par `Type` (`MGPropertyGridDescriptorCache`) : la reflexion n'a lieu qu'au changement de type ; jamais de `type.GetProperties()` par frame.
- `MGPropertyGridEditorKind` : `Bool`, `Int`, `Float`, `Double`, `String`, `Color`.
- Contrat interne des editeurs (classes imbriquees de `MGPropertyGrid`) : `Element`, `IsEditing`, `ApplyValue(value, force)`, event `ValueCommitted`, `SetReadOnly`, `ApplyTheme`, `Dispose`.
- Regles de commit : `bool` commit immediat au toggle ; `int`/`float`/`double`/`string` commit sur Enter ou perte de focus, parsing `InvariantCulture` ; une saisie numerique invalide n'appelle jamais le setter, ne jette pas, et est signalee via `MGThemePropertyGridSettings.InvalidEditorBorderBrush`. Le setter n'est invoque que si la valeur a reellement change.
- Editeur couleur : `MGPropertyGridEditorKind.Color` + `PropertyGridColorAdapter`, qui convertit vers/depuis `ColorValue` pour XNA `Color`, `Vector3`/`Vector4` et `System.Numerics.Vector3`/`Vector4`.

### Cycle de vie et refresh

- `SelectedObject` : reconstruit la vue (`RebuildView`) uniquement si le type change (ou si `ICustomTypeDescriptor` est implique, car les descriptors peuvent alors varier par instance) ; sinon simple relecture des valeurs.
- `RefreshVisibleValues()` est concu pour etre appele a chaque frame : il ne reconstruit jamais l'UI, ignore les categories repliees, les lignes hors du `ScrollViewer.ContentViewport`, et les editeurs dont `IsEditing == true` (protection de la saisie en cours) ; il compare avec `LastKnownValue` et ne touche l'editeur visuel qu'en cas de difference.
- L'etat replie/deplie est persiste par nom de categorie et survit aux changements d'objet de meme type.

### Template et theme

- Template `MGControlTemplateCatalog.PropertyGridTemplateName` (`"PropertyGrid.Default"`), parts `PART_OuterBorder` / `PART_ScrollViewer` / `PART_CategoriesPanel`.
- Chrome dans `MGThemePropertyGridSettings` (`MGTheme`), contrepartie declarative dans `MGUI.Core/UI/XAML/Themes.cs`, valeurs dans `BuiltInThemes.xaml`.
- `LabelColumnWidth` ajuste la colonne des libelles sur toutes les lignes existantes.

## Inspector

Controle : `MGUI.Core/UI/Inspector/MGInspector.cs` (`MGInspector`, `MGSingleContentHost`, ADR-0042). Panneau de details a la maniere du Details d'Unreal et de l'Inspector d'Unity : categories et groupes repliables, proprietes indentees, une colonne de libelles commune a toutes les lignes avec un separateur deplacable, un editeur de valeur par propriete et une colonne de reinitialisation. Sample : page `Inspector` de `MGUI.Samples` (`MGUI.Samples/Controls/Inspector.xaml.cs`).

### Modele

- `InspectorBuilder` construit un `InspectorTree` immuable de `InspectorNode` : `Category`, `Group`, `Property`, `CustomRow` (element fourni par l'hote, sur toute la ligne ou dans la colonne valeur), `Decorator` (`Header`). L'identifiant d'un noeud est son chemin (`Transform/Position`) ; un nom en double ou contenant `/` leve `ArgumentException`.
- `IInspectorProperty<T>` : valeur typee, lecture seule, grise (`IsEnabled`), valeur mixte, valeur par defaut (`CanResetToDefault`, `ResetToDefault`), cle d'editeur, metadonnees (`InspectorPropertyMetadata` : min, max, pas, multiligne). `InspectorProperty<T>` en est l'implementation par delegues ; `InspectorReflection.AddProperties` en construit par reflexion (`Category` dont `A|B` donne le groupe `B`, `DisplayName`, `Description` en infobulle, `Browsable(false)`, `ReadOnly`, `DefaultValue`), avec un cache par type et des accesseurs types. Les options (`InspectorReflectionOptions`) choisissent en plus le groupe avance (`IsAdvanced`), les metadonnees (`MetadataResolver`) et la cle d'editeur (`EditorKeyResolver`) de chaque propriete. La surcharge `AddProperties(InspectorNodeBuilder, ...)` range les proprietes sous un noeud de l'hote (un groupe par composant) : la categorie par defaut directement, les autres dans un groupe par categorie.
- `IInspectorProperty.IsOverridden` (membre d'interface par defaut, faux) : vrai quand l'objet fixe lui-meme la valeur au lieu de la prendre d'un parent ou d'une definition (materiau qui surcharge son parent) ; la ligne affiche alors son libelle en gras, lu a chaque rafraichissement. Les noms affiches (categories, groupes, en-tetes, proprietes) s'affichent tels qu'ecrits, crochets compris : le gras est `MGTextBlock.IsBold`, jamais une balise.
- `IInspectorProperty.ErrorMessage` (membre d'interface par defaut, nul ; `InspectorProperty<T>.WithErrorMessage(Func<string>)`, ADR-0045) : une ligne de texte sous la ligne de la propriete, dans la colonne des valeurs (apres la colonne des libelles et le separateur, ou sous les valeurs d'une ligne sur deux niveaux), couleur `PropertyGrid.InspectorErrorColor`. Elle n'existe que si le message est non vide ; `RefreshValues` le relit et ne touche la ligne que si le texte change (comparaison de valeur, aucune allocation sinon), et seule la ligne de cette propriete est remesuree. Une propriete sans erreur garde la hauteur d'une ligne. La recherche garde la ligne avec sa propriete.
- `IInspectorValueEditor.InputErrorMessage` (membre d'interface par defaut, nul ; ADR-0046) : un editeur de nombre ou de vecteur qui refuse un texte illisible y met "'<texte>' is not a number." ; la ligne l'affiche aussitot, sans attendre `RefreshValues`, sous l'erreur de la propriete. La prochaine valeur appliquee, `Bind` et `Unbind` l'effacent.
- L'annulation appartient a l'hote : `IInspectorValueWriter` (options de reflexion) ou le setter des proprietes a delegues enregistre l'entree d'historique autour de l'ecriture.
- `IInspectorExpansionStore` garde l'etat replie par identifiant de noeud, d'un arbre a l'autre ; `InMemoryInspectorExpansionStore` par defaut, l'hote fournit le sien pour le persister.

### Vue et cycle de vie

- `Tree` : l'hote construit un nouvel arbre a chaque selection. `InspectorTree.CollectVisible` aplatit les noeuds visibles selon l'etat replie, sans allocation ; une ligne (`InspectorRow`) est creee a sa premiere apparition et gardee jusqu'au prochain arbre. Pas de virtualisation a hauteur variable : les lignes hors du viewport ne sont ni rafraichies, ni dessinees, ni testees au pointeur.
- `RefreshValues()` : appele par l'hote (typiquement une fois par image) ; met a jour l'etat grise, la fleche de reinitialisation et l'editeur des seules lignes visibles, sans allocation quand rien n'a change. Un editeur en cours d'edition n'est pas ecrase.
- Colonne de libelles : `LabelColumnWidth` en pixels (evenement `LabelColumnWidthChanged` pour la persister), bornee a [`MinimumLabelColumnFraction`, `MaximumLabelColumnFraction`] de la largeur ; le separateur se deplace a la souris (`IActiveMouseDragCapture`). Le retrait (`IndentWidth`) est pris dans la colonne de libelles, si bien que les valeurs des lignes sur une seule hauteur restent alignees quelle que soit la profondeur.
- Double-clic sur le separateur (ADR-0075) : la colonne prend la largeur du plus long nom parmi les lignes depliees et filtrees (meme hors de la zone de defilement) qui gardent leur nom a cote de la valeur, dans les bornes ci-dessus ; les titres de categorie ne comptent pas.
- Deux niveaux (ADR-0074) : quand un axe de vecteur n'a plus la place d'environ cinq caracteres a droite du nom, la ligne montre le nom au-dessus et les valeurs dessous sur toute la largeur. La forme ne depend que des largeurs (ascenseur toujours compte), ne change pas pendant qu'un separateur est tire, et s'applique a la mise a jour qui suit le changement de largeur. La ligne du nom garde son separateur, dont le trait n'y apparait qu'au survol et pendant le glissement.
- Un nom qui ne tient pas finit par "..." (caractere U+2026) et son infobulle le montre en entier, suivi de la description.
- Recherche : `SearchText` (ou le champ optionnel `SearchBox`, `IsSearchBoxVisible`) garde les noeuds dont le nom affiche contient le texte, leurs ancetres et tout le contenu d'une categorie ou d'un groupe correspondant ; l'etat replie est ignore pendant la recherche et retrouve ensuite.

### Editeurs de valeur

- Contrat public `IInspectorValueEditor` (`Bind`, `Unbind`, `Refresh(force)`, `IsEditing`) ; base typee `InspectorValueEditor<T>` qui compare la valeur typee avant d'afficher (pas de boxing), affiche `—` pour une valeur mixte et relit la propriete apres chaque ecriture.
- `InspectorEditorRegistry` par controle (`EditorRegistry`) : fabrique par (cle d'editeur, type), puis par type, puis liste deroulante pour une enumeration, sinon texte en lecture seule (`InspectorReadOnlyTextEditor<T>`). Par defaut : `bool`, entiers et flottants (bornes par les metadonnees, culture invariante), `string` (multiligne selon les metadonnees), enumerations, `Color` XNA, vecteurs XNA et System.Numerics a axes colores (X rouge, Y vert, Z bleu, W gris ; un axe modifie ecrit tout le vecteur), et les `Vector3`/`Vector4` en couleur avec la cle `color`. L'hote enregistre ses propres editeurs (selecteur d'asset...).
- Les editeurs sont reutilises d'un arbre a l'autre, par fabrique : changer de selection vers un objet du meme type ne cree aucun editeur.
- Champs numeriques et axes de vecteur : pour un type a virgule, une virgule unique sans point est lue comme separateur decimal (`0,25` = 0.25) ; l'affichage garde le point et les entiers ne changent pas (ADR-0053). `NaN` est refuse ; un infini est borne par les metadonnees. Un texte en cours de saisie est valide sur son objet quand l'arbre change ; `CommitPendingEdit()` le valide a la demande de l'hote, avant qu'il change ou recharge l'objet lu par l'arbre. Edition de plusieurs objets : une propriete qui implemente `IInspectorMultiTargetProperty<T>` recoit la modification d'un axe pour chaque objet (`TryUpdateEachValue`), les autres axes de chacun restent intacts.
- Affichage des nombres (ADR-0075) : au repos, six chiffres significatifs (partie entiere gardee de 100000 a 1e9) ; la valeur entiere tant que le champ a le focus. L'affichage n'ecrit jamais la valeur.
- Detection de changement sans boxing (`InspectorValueComparer<T>`) : comparaison d'octets pour une struct sans `IEquatable<T>` ni reference ; une struct qui contient des references et n'implemente pas `IEquatable<T>` passe encore par le comparateur par defaut, qui alloue.

### Theme

Pas de template ni de section de theme propre en V1 : les lignes lisent `MGThemePropertyGridSettings` (fond et hauteur des en-tetes de categorie, separateur de lignes) et sept valeurs propres a l'Inspector : bordure des en-tetes (`CategoryHeaderBorderBrush`, `CategoryHeaderBorderThickness`), bordure et fond des cases de fleche, de valeur et de reinitialisation (`CellBorderBrush`, `CellBorderThickness`, `CellBackground`) separateur de ses lignes (`InspectorRowSeparatorBrush`, `RowSeparatorBrush` s'il est nul) et couleur de la ligne d'erreur (`InspectorErrorColor` : rgb(255,107,107) en `Dark` et `Dark_Blue`, rgb(178,34,34) en `Light_Gray`). Leurs valeurs par defaut gardent la bordure noire de 1 px de `MGBorder` et le fond `Border` du theme ; la bordure des en-tetes ne vaut que pour les categories, un en-tete de groupe garde le separateur de lignes. Le theme `Dark` retire les bordures et le fond des cases, ne garde sous chaque en-tete qu'un trait et dessine ce trait et les separateurs de l'Inspector en gris clair rgb(70,70,70), la couleur du separateur de colonnes (ceux de `MGPropertyGrid` restent rgb(63,63,63)). Une section `MGThemeInspectorSettings` est un point ouvert.

## Systeme de graphe a noeuds

Deux couches :

- Controles publics dans le namespace `MGUI.Core.UI` : `MGGraphView`, `MGGraphNode`, `MGGraphPort`, `MGGraphCommentBox` (`MGUI.Core/UI/MGGraphControls.cs`).
- Modele et services dans `MGUI.Core.UI.Graph` (`MGUI.Core/UI/Graph/`) : dossiers `Commands/`, `Interaction/`, `Model/`, `Presentation/`, `Rendering/`, `Serialization/`, `Validation/`.

### Modele document

`GraphDocument` (`Graph/Model/GraphDocument.cs`) est la source de verite : `Nodes`, `Edges`, `Comments`, metadata, event `GraphChanged`. Chaque element porte un `Guid` stable. `GraphNodeModel` (type de noeud, titre, position, taille optionnelle, ports, proprietes, `EditorMetadata`, collapse), `GraphPortModel` (direction, `GraphValueType`, `GraphPortCardinality`, required), `GraphEdgeModel`, `GraphCommentModel` (bounds monde, titre, texte, couleur). `GraphValueType` inclut `Texture` (pas `Texture2D`) et `Wildcard`.

### Synchronisation document -> vue

`GraphDocumentViewSynchronizer` (`Graph/Presentation/GraphDocumentViewSynchronizer.cs`, interne) maintient des dictionnaires `Guid -> controle` pour noeuds, ports et commentaires :

- cree/reutilise/supprime les controles enfants du `NodesCanvas` (un `MGCanvas`) ; position via `GraphViewportTransform.WorldToLayout` puis `MGCanvas.SetLeft/SetTop`.
- culling par viewport (`GraphCullingService`) : les controles hors viewport (avec `CullingPadding`) sont `Visibility.Collapsed` et reutilises ; diagnostics dans `MGGraphView.CullingDiagnostics`.
- ports poses dans la grille `PortsPanel` du noeud, colonnes input/output ; taille auto du noeud mesuree quand `model.Size` est null (taille monde memorisee via `GraphSelectionManager.SetAutoMeasuredWorldSize` pour la selection rectangle).
- bounds de commentaire normalises pour contenir le texte (`MGGraphCommentBox.MeasureRequiredHeight`), sauf pendant l'edition du commentaire.
- zoom applique aux controles (`ApplyZoomScale` : taille de police et paddings).

Toute mutation du document declenche `SynchronizeDocument()` (abonnement a `GraphChanged`). `OnThemeChanged` resynchronise avant la propagation du theme aux descendants.

### Rendu des edges

Les edges ne sont PAS des `MGElement` : `MGGraphSurfaceCanvas` (`Graph/Presentation/`) les dessine centralement en courbes de Bezier echantillonnees en polylignes, mises en cache dans `GraphEdgeGeometryCache` (cle : extremites, epaisseur, zoom, nombre de segments ; `RetainEdges` a chaque synchronisation). Un edge n'est dessine que si ses bounds approximatifs intersectent le viewport, sauf s'il est selectionne.

### Undo / redo et commandes

`GraphCommandStack` (`Graph/Commands/`) est local a la vue (`MGGraphView.Commands`). Les commandes mutent uniquement le modele ; l'UI se resynchronise. Commandes : `CreateNodeCommand`, `DeleteNodeCommand`, `MoveNodeCommand`, `MoveNodesCommand`, `ResizeNodeCommand`, `ConnectPortsCommand`, `DisconnectPortsCommand`, `CreateCommentCommand`, `DeleteCommentCommand`, `MoveCommentCommand`, `ResizeCommentCommand`, `EditCommentCommand`, `GraphBatchCommand` (groupement en une entree d'undo).

### Ports et connexions

- Ports types : direction + type de valeur + cardinalite + flag required.
- `GraphTypeCompatibilityService` (`Graph/Validation/`) valide direction source/cible, compatibilite de types, doublons, cardinalite single de la cible (connexion refusee, jamais remplacee automatiquement) et prevention de cycles optionnelle.
- `GraphConnectionController` (`Graph/Interaction/`) pilote le drag de connexion ; lacher sur une zone vide ouvre la palette (`GraphNodePalette.GetDefinitions(draggedPort)`) filtree par compatibilite et connecte automatiquement le premier port compatible du noeud cree.

### Edition de commentaire

Double-clic sur un `MGGraphCommentBox` -> `MGGraphView.TryBeginCommentEdit` : le `BodyTextBox` (un `MGTextBox` du template) devient editable et prend le focus. `Escape` annule, `Ctrl+Enter` commite, la perte de focus hors du commentaire commite. Le commit passe par `EditCommentCommand` (annulable) et re-normalise les bounds pour contenir le texte. Le texte affiche est `Text` si non vide, sinon `Title` (champ conserve pour la serialisation).

### Presse-papiers

`Ctrl+C` / `Ctrl+V` et menu contextuel Copy/Paste. Format : prefixe `"MGUI.GraphClipboard.v1"` suivi du JSON `GraphSerializer` du sous-graphe selectionne. Le paste regenere tous les `Guid`, place a la position du pointeur (snappee si `SnapToGrid`) et selectionne le contenu colle. Le presse-papiers OS passe par `StringClipboard` (`MGUI.Core/UI/Text/StringClipboard.cs`).

### Validation et serialisation

- `GraphDocumentValidator` valide edges et ports d'entree required ; il ne possede aucune presentation. L'hote pose `EditorMetadata` `HasError` / `HasWarning` (`"true"`/`"1"`/`"yes"`) sur les noeuds puis appelle `SynchronizeDocument()`.
- `GraphSerializer` (`Graph/Serialization/`) : JSON versionne via DTO (jamais de controles serialises) ; les types de noeuds inconnus sont preserves comme donnees ; `GraphMigrationService` gere les versions.

### Templates et theme

Templates dans `MGControlTemplateCatalog` : `GraphViewTemplateName`, `GraphNodeTemplateName`, `GraphPortTemplateName`, `GraphCommentBoxTemplateName`. Chrome dans `MGThemeGraphSettings` (`MGTheme.Graph`). Details des parts et tokens : `Docs/graph-view-v1-guide.md`.

## TreeView : edition des lignes

`MGTreeView` et `MGTreeViewItem` construisent une ligne par element (pas de virtualisation) et se modifient ligne par ligne :

- `AddItem` ajoute a la fin ; `InsertItem(index, item)` place la ligne a `index` parmi les enfants (ou parmi les racines sur l'arbre). Un index hors limites leve `ArgumentOutOfRangeException` et rien ne change ; sur un element, un enfant deplace parmi ses freres se compte sans lui. Sur un element, une ligne qui a deja un parent le quitte d'abord.
- `ScrollIntoView` (appele par `SelectItem`) ne deplace pas la vue quand la ligne est deja visible. Quand des lignes ont change depuis la derniere mise en page, la vue defile apres la suivante, dans la meme image a l'ecran. La demande en attente est oubliee quand la ligne, ou une ligne au-dessus d'elle, quitte l'arbre, et quand la selection est videe.
- `RemoveItem` retire une ligne ; le triangle suit le premier enfant qui entre et le dernier qui sort.
- La liste des lignes visibles, lue par le clavier et le defilement, est marquee perimee par chaque ajout, retrait, ouverture ou fermeture, et refaite a sa prochaine lecture : un lot d'ajouts ne la refait qu'une fois.

## ColorPicker

Environ 40 fichiers dans `MGUI.Core/UI/Color/`. Utilisation : `Docs/mgui_colorpicker_usage_guide.md`.

- **`ColorValue`** : RGBA float + color space. Existe parce que XNA `Color` est byte-based et ne peut pas representer HDR ni Linear ; `ToXnaColor()` est toujours une conversion LDR explicite et clampee.
- **Controles** : `MGColorField`, `MGColorPicker`, `MGColorPickerPopup`, `MGColorPaletteView`, `MGColorPreview`, `MGColorSlider`, `MGColorSwatch` ; modeles purs testables : `MGColorPickerModel`, `MGColorFieldModel`, `MGColorTextInputModel`.
- **Commit modes** (`ColorEditCommitMode`) : `Live`, `OnMouseRelease`, `ExplicitOkCancel`. La selection dans une palette respecte le mode (commit immediat en Live/OnMouseRelease, preview en attente en ExplicitOkCancel).
- **Undo pilote par l'hote** : `IColorEditTransaction` via `ColorPickerOptions.EditTransaction` (`NoOpColorEditTransaction` par defaut) ; une transaction par drag, fermee au mouse release.
- **Eyedropper** : contrat hote `IColorPickService` (`bool BeginPick(...)`) ; MGUI.Core n'implemente pas la capture ecran.
- **Palettes** : `MGColorPalette` + `MGColorPaletteStore` (palette Recent dedupliquee, remontee en tete, plafonnee par `MaxRecentColors` ; `ProjectPalettes` + `AddProjectPalette` / `ExportPalette` / `TryImportProjectPalette` ; aucun acces filesystem dans MGUI.Core). `MGColorPaletteSerializer` : JSON avec regles de tolerance a l'import (nom de palette manquant -> `Palette`, swatch sans nom -> `Color n`, noms dupliques -> `Name (2)`, color space inconnu -> diagnostic + repli sRGB, swatches invalides ignores avec diagnostics).
- **Performance** : gradients caches par cle taille/canal/couleur de base (`MGColorSlider`) et taille/espace/plage (Hue + Kelvin du picker), regeneres au resize ou au changement de parametre, jamais par draw.

## MessageBox

`MGUI.Core/UI/MGMessageBox.cs` (ADR-0018) : question modale sur tout le bureau — un titre, un message, 1 a 3 boutons libelles.

- **Usage** : `MGMessageBox.Show(desktop, title, message, buttonLabels, defaultButtonIndex, cancelButtonIndex, closed)` ; `closed(int)` recoit l'indice du bouton choisi, **exactement une fois**, apres que la boite a quitte l'hote. Titre et message sont du texte brut (jamais de mise en forme inline), le message passe a la ligne (largeur 280 a 520).
- **Hote** : la boite est une `MGOverlay` de `MGDesktop.OverlayHost`, qui doit etre modal (`IsModal`, sinon `InvalidOperationException`). Tant qu'elle est ouverte, aucune autre fenetre du bureau ne recoit la souris ni le clavier (fenetres imbriquees et flottantes comprises : seule la fenetre de la surcouche traite les entrees, `FocusInputPolicy.ShouldProcessWindowInputs`), et `MGDesktop.ShouldCaptureGameplayInput()` est vrai. A l'inverse, `MGWindow.PushModalWindow` ne bloque que la fenetre proprietaire.
- **Clavier** : chemin de navigation du bureau (`UINavigationAction`), brut ou semantique. Entree / Espace activent le bouton qui a le focus, le bouton par defaut a l'ouverture ; Tab passe d'un bouton a l'autre ; Echap choisit le bouton d'annulation. Le focus est ramene sur le bouton par defaut s'il quitte les boutons (un clic sur le texte, par exemple) tant que la boite est la surcouche active.
- **Enchainement** : ouvrir une autre boite depuis `closed` est permis ; elle devient la surcouche active et l'entree qui a ferme la precedente ne l'atteint pas (un bouton ne se declenche qu'au relachement d'un appui recu par lui-meme ; une touche n'est envoyee qu'une fois, a un seul element). Une boite ouverte par-dessus une autre surcouche passe devant elle (`ZIndex`), et lui rend la main a sa fermeture.
- **Pas de file** : MGUI ne met pas les boites en attente ; un hote qui peut poser plusieurs questions a la fois tient sa propre file.
- Tests : `MGUI.Tests/MessageBox/MGMessageBoxTests.cs`. Sample : page `MessageBox` du Compendium (`MGUI.Samples/Controls/MessageBox.xaml`).

## Docking (vue d'ensemble)

`MGUI.Core/UI/Docking/` : modele dans `DockLayout/`, controles dans `Controls/`.

- **`DockLayoutModel`** : arbre de `DockNode` — `DockSplitNode` (orientation, `SplitRatio`, tailles minimales), `DockTabGroupNode`, `DockPanelNode` — plus un store auto-hide par `AutoHideSide` ; event `LayoutChanged` ; `ValidateTree()`, `FindNodeById`, `FindPanelById`.
- **`MGDockHost`** (`MGSingleContentHost`) : racine du systeme ; `LayoutModel` -> reconstruction de l'arbre visuel ; events `PanelAdded` / `PanelRemoved` / `PanelClosing` / `ActivePanelChanged` / `DockLayoutChanged` ; pile maximize/restore ; docking par proximite (`ProximityDockingEnabled`, `ProximityBandWidth`) ; parts `PART_PreviewOverlay`, `PART_DropIndicators`, `PART_LeftAutoHideStrip` / `PART_RightAutoHideStrip` / `PART_TopAutoHideStrip` / `PART_BottomAutoHideStrip`, `PART_AutoHideDrawer`.
- **`PanelClosing`** (`EventHandler<CancelEventArgs<DockPanelNode>>`, T4.5) : leve AVANT tout retrait qu'un geste **utilisateur** decide, un panneau a la fois, pour laisser un abonne l'annuler (`args.Cancel = true`) — l'hote de l'editeur s'en sert pour demander s'il faut enregistrer un ecran modifie avant de le fermer. Chemins couverts : la croix d'un onglet, "Close Others"/"Close All" (un panneau refuse reste, les autres du meme lot se ferment quand meme, un par un) ; l'onglet d'une fenetre flottante (modele ou autonome) ; la fermeture du tiroir d'auto-hide ; la fermeture d'une fenetre flottante **entiere** (`MGWindow.TryCloseWindow`, sa croix ou du code applicatif) — l'hote s'abonne alors au `WindowClosing` annulable de la fenetre flottante et leve `PanelClosing` pour chacun de ses panneaux dans l'ordre, annulant la fermeture de la fenetre au premier refus ; les panneaux deja demandes avant ce refus, dans la meme passe, gardent ce que leur abonne a fait (pas d'annulation retroactive). PAS leve pour un retrait programmatique : `RemovePanel` ou `CloseFloatingWindow` appeles directement par le code applicatif. Sample : la case "Unsaved changes" du panneau Scratchpad dans `DockingDemo`.
- **Cause de fermeture et fermeture par code** (ADR-0018) : les arguments de `PanelClosing` sont toujours un `DockPanelClosingEventArgs` (le type de l'evenement ne change pas, on caste) ; `ClosingFloatingWindow` nomme la fenetre flottante quand c'est la fermeture de cette fenetre **entiere** qui leve l'evenement, et vaut null sur tous les autres chemins. Un abonne qui refuse pour poser une question asynchrone ferme ensuite le panneau par `MGDockHost.ClosePanel(DockPanelNode)` : meme effet que la fermeture utilisateur une fois `PanelClosing` passe (panneau ancre, auto-masque, ou dans une fenetre flottante suivie par l'hote ; `PanelRemoved` leve ; une fenetre flottante videe se ferme), sans lever `PanelClosing`. `ClosePanel` trouve le panneau par le modele (`LayoutModel`) et les fenetres flottantes suivies, jamais par le registre, comme les chemins utilisateur : `RemovePanel` ne suffit pas, puisqu'un panneau detache dans une fenetre flottante quitte le registre, et qu'un panneau ancre directement dans le modele par `DockOperation.DockAsTab` sans `RegisterPanel` (ainsi l'editeur de CasaEngine ouvre ses documents) n'y est jamais entre. Pour une fenetre entiere, l'abonne rappelle `ClosingFloatingWindow.TryCloseWindow()` apres sa reponse : les panneaux restants sont redemandes, dans l'ordre.
- **Drag & drop** : `DockDragData`, `DockDropCalculator`, `DockDropTarget`, `DockZone` ; retour visuel via `MGDockDropIndicators` et `MGDockPreviewOverlay`. **Cible de depot (ADR-0036)** : `MGDockHost.CurrentDropTarget` est une seule instance de `DockDropTarget`, gardee par l'hote et reecrite a chaque recalcul (plus de cible creee a chaque image d'un glissement) ; `PropertyChanged` de `CurrentDropTarget` est leve quand la cible apparait, disparait ou change une valeur, pas quand un recalcul trouve les memes valeurs ; `GetDropTarget` rend cette meme instance. Un appelant qui veut garder une cible copie ses valeurs : l'instance est reecrite au recalcul suivant. Les cibles que le calcul remplit (zones du calculateur, cible de centre, cible de reordonnancement) sont gardees aussi et remplies sur leurs huit champs a chaque usage (`DockDropTarget.Set`) : aucun champ ecrit apres coup (`TabIndex`, `IsSplitterDrop`, `SplitterNode`) ne survit dans la cible suivante.
- **Controles** : `MGDockSplitContainer` + `MGDockSplitterBar` (`DockSplitSizing`), `MGDockTabGroup` + `MGDockTabItem`, `MGDockAutoHideStrip` + `MGDockAutoHideDrawer`, `MGFloatingDockWindow` (fenetre `MGWindow` flottante rattachee a son `OwnerHost`). `MGDockSplitContainer`, `MGDockTabGroup` et `MGDockAutoHideDrawer` sont des `MGContentHost` : chaque contenu de panneau qu'ils prennent ou rendent (reconstruction de l'arbre, changement d'onglet, flottement, tiroir) est annonce a la chaine des hotes de contenu, donc a l'index des noms de la fenetre, et une fenetre flottante rend son contenu quand l'hote cesse de la suivre (ADR-0015). Un `Name` pose dans le contenu d'un panneau est ainsi resolu par la fenetre tant que le panneau est affiche, et refuse s'il y est deja.
- **`DockableRegistry`** : definitions de panneaux par id (`DockableDefinition`, `DockableType`), events `OnShown` / `OnHidden` / `OnClosed` / `OnActivated` ; assigner `MGDockHost.DockableRegistry` synchronise automatiquement la visibilite.
- **Persistence** : `DockLayoutSerializer.ToJson` / `FromJson` (DTO versionne) ; extensions `MGDockHost.SaveLayoutToJson()` et `LoadLayoutFromJson(json, panelFactory)` ou `panelFactory` recree le contenu des panneaux par id.
- **Theme et templates** : `MGThemeDockingSettings` (`MGTheme.Docking`) ; templates `Dock.TabItem.Default`, `Dock.AutoHideDrawer.Default`, `Dock.AutoHideStrip.Default`, `Dock.Splitter.Default` dans `MGControlTemplateCatalog`.
- **Titres de panneau** (ADR-0057) : `DockPanelNode.Title` est une donnee (souvent un nom de fichier ou d'asset). Le docking l'affiche telle quelle partout (onglet, gabarit remplace compris, bande et tiroir d'auto-hide, textes de remplacement d'un panneau sans contenu, menus de panneaux, barre de titre d'une fenetre flottante) : la mise en forme inline n'y est pas lue, un titre ne peut donc pas porter de balisage. Partout ailleurs, `[b]` et les autres codes restent interpretes.
- Composition en code uniquement (pas de wrapper XAML) ; demo : `MGUI.Samples/Features/DockingDemo.cs`.

## NumericUpDown, WrapPanel, Canvas

### MGNumericUpDown

`MGUI.Core/UI/MGNumericUpDown.cs` : sous-classe publique de `MGTextBox`, valeur `double`. Proprietes `Minimum` / `Maximum` / `Value` / `Increment` / `DecimalPlaces` / `FormatString` + event `ValueChanged`. La logique pure (coercion, validation de configuration, arrondi, parsing invariant, formatting, `TryIncrease` / `TryDecrease`, bornes) vit dans `MGUI.Core/UI/NumericUpDown/MGNumericUpDownModel.cs`. Template `NumericUpDown.Default`, parts `PART_SpinnerHost` / `PART_IncreaseButton` / `PART_DecreaseButton`. Clavier : Up/Down/PageUp/PageDown/Home/End/Enter. La perte de focus normalise le texte valide ou restaure la derniere valeur sur parse invalide ; les boutons spinner se desactivent selon `IsReadonly` et les bornes. XAML : `NumericUpDown` et alias `NUD`.

### MGWrapPanel

`MGUI.Core/UI/Containers/MGWrapPanel.cs` : `MGMultiContentHost` exposant `Orientation` et `Spacing` ; wrap deterministe dans l'ordre des enfants ; mesure et arrangement delegues au moteur pur `MGWrapPanelLayoutEngine` (teste sans rendu). Pas d'alignement/justification par ligne. Variante virtualisee : `MGUI.Core/UI/Containers/VirtualizingWrapPanel.cs`.

### MGCanvas

`MGUI.Core/UI/Containers/MGCanvas.cs` + `MGCanvasLayoutEngine.cs` : `MGMultiContentHost` avec API attachee statique `MGCanvas.SetLeft` / `SetTop` / `SetRight` / `SetBottom` (+ getters, `int?`). Precedence : Left gagne sur Right, Top gagne sur Bottom ; sans coordonnees, arrangement a l'origine. Coordonnees stockees dans des champs types de `MGElement`, exposees aussi par les proprietes liables `CanvasLeft` / `CanvasTop` / `CanvasRight` / `CanvasBottom` (`int?`, sans allocation), avec invalidation de layout automatique (ADR-0016). XAML : attributs `CanvasLeft` / `CanvasTop` / `CanvasRight` / `CanvasBottom` sur les noeuds enfants. Pas de `ZIndex` public : ordre de dessin et de hit-test = ordre naturel des enfants. Conteneur neutre pour l'input. C'est la surface hote du graphe (`MGGraphView.NodesCanvas`).

## Slider

`MGUI.Core/UI/MGSlider.cs` : un changement de valeur leve `ValueChanged` (un `EventArgs<float>` alloue par changement tant qu'il a des abonnes) puis `ValueChangedNonAlloc` (`EventHandler<(float PreviousValue, float NewValue)>`, sans allocation), avec les memes valeurs ; le label de valeur est deja a jour quand ils sont leves. Le label (`ShowValueLabel`, `ValueLabelFormat`) est formate par `float.TryFormat` dans un tampon prive, et une chaine n'est construite que si le texte affiche change. Le label a sa propre place, a droite d'un slider horizontal et sous un vertical, mesuree sur les bornes, pour que le curseur ne le recouvre jamais (ADR-0077). `DrawSelf` dessine la surcouche de survol et de glissement sans liste. `MGUI.Core/UI/Color/MGColorSlider.cs` suit le meme modele : `ValueChangedNonAlloc` et `ValueChangingNonAlloc`. Un glissement de slider n'alloue rien sur son propre chemin, de l'entree au dessin (ADR-0022) ; un texte de label qui change vraiment alloue encore (chaine et pipeline de `MGTextBlock`).

Un controle n'agit sur un relachement que s'il a lui-meme recu l'appui, sur sa partie visible et non couverte (ADR-0079) : un slider (appui sur la piste), `MGComboBox` (l'en-tete ; dans la liste ouverte, les elements), `MGColorField`, `MGColorPaletteView`, `MGProgressButton` et `MGListBox` (appui sur un element). Un glisser commence ailleurs (splitter, barre de defilement, autre controle) n'y fait rien ; presser un element et relacher sur un autre selectionne celui du relachement. Le format du label de valeur d'un slider suit la culture du PC ; une assembly hote peut en imposer une (`ValueLabelProvider`, interne).

## Allocation par image des controles

Mesure et cible (`MGUI.Tests/Architecture/ControlFamilyAllocationMeasurements.cs` pour les chiffres, `ControlFamilyZeroAllocationTests.cs` pour les affirmations) : `MGDesktop.Update` puis `MGDesktop.Draw` allouent 0 octet par image, total exact sur 500 images apres 500 de chauffe, au repos et pendant l'interaction nommee. Sont a zero : `MGScrollViewer` au repos, `MGListBox`, `MGListView`, `MGTreeView`, `MGTabControl`, `MGContextMenu`, `MGMenuBar` (repos et survol), `MGGrid` avec une selection au repos, `MGDockHost` au repos (separations, masquage automatique, onglet cache) et pendant un glissement d'onglet (centre, zones de separation, bords de l'hote, barres de separation, reordonnancement, bandes de proximite, aucune cible), `MGTextBox` avec le focus au repos, fenetre en `SizeToContent`.

Regles tirees de ce travail, a suivre dans un nouveau controle :

- pas d'abonnement d'un element a ses propres evenements `OnBeginUpdate`, `OnBeginUpdateContents`, `OnEndDraw` : un abonne fait construire les arguments de l'evenement a chaque image. Utiliser les crochets internes `BeginUpdateInternal`, `BeginUpdateContentsInternal`, `EndingDrawInternal`, `EndDrawInternal` de `MGElement`, appeles juste avant l'evenement ;
- pas de `foreach` sur `GetChildren()` ni sur une enumeration `yield` dans `Update`, `Draw` ou la recherche de l'element survole : dessiner les enfants directement, ou remplir une liste gardee (`MGElement.AddChildrenTo`) ;
- `GetVisualTreeChildren` rend une liste gardee, reverifiee a chaque appel et jamais modifiee une fois rendue ;
- pas de `Enum.HasFlag`, de LINQ, de fermeture ni de `params` dans ces chemins ; une definition de clip, un nom ou une brosse qui ne change pas d'une image a l'autre est garde avec ce qui l'invalide ;
- un changement de comportement visible n'est pas un moyen d'arriver a zero : chaque correction est prouvee par un journal fige des appels de dessin pris sur le code d'avant.

Restes connus, hors de `MGUI.Core` ou en attente d'une decision : les objets d'evenement de la souris et du clavier crees par `MGUI.Shared/Input` (molette 56 octets, clic 464, touche 696), les `ClipDefinition` d'un contenu defile sur des decalages toujours nouveaux, la geometrie du curseur de `MGTextBox` qui relit `MGTextBlock.Lines` a chaque changement de texte, et `FillPolygon` des backends reels qui copie ses sommets.

Formes, notation, bordure en surbrillance et onglets de dock (mesures et affirmations dans `ShapeDrawAllocationTests.cs`, `RatingTriangleAllocationTests.cs`, `HighlightBorderBrushAllocationTests.cs`, `DockGroupChangeAllocationTests.cs`) : `MGEllipse`, `MGPolygon` et `MGPathLite` gardent une geometrie de clip triangulee et sa definition par usage (remplissage par pinceau, clip propre, une par figure remplie pour un chemin), refaites quand le tableau de sommets, la translation ou les bornes changent : 0 octet au repos, une reconstruction par deplacement ou redimensionnement ; le triangle de `MGRatingControl` et les animations `Progress` et `Scan` de `MGHighlightBorderBrush` (coins droits et anneau a coins arrondis) dessinent a 0 octet, avec des tampons gardes par thread ; `MGDockTabItem` garde le pinceau de son lisere avec sa couleur, si bien qu'un changement de survol ne cree plus de pinceau. Deux regles en decoulent : un cache cle sur la reference d'un tableau suppose que ce tableau est remplace et jamais ecrit en place ; un tampon garde par thread suppose qu'aucun appel fait pendant son usage ne redessine avec le meme type.

## Limites connues

- Slider : un label dont le texte change vraiment alloue (voir la section Slider).
- PropertyGrid : editeurs limites a `Bool` / `Int` / `Float` / `Double` / `String` / `Color` ; pas d'enum, de collections, d'objets imbriques, d'undo/redo, de multi-selection ni de recherche/filtrage (voir le fichier de taches).
- Graphe : pas de cut/duplicate, recherche, minimap, blackboard, reroutes, sous-graphes, bookmarks, align/distribute, integration PropertyGrid, ni de couche compilation/debug (voir le fichier de taches).
- ColorPicker : pas de surfaces de preview avancees, d'outils d'authoring (gradient editor, harmonies), de simulations de daltonisme ni de formats `.mgpalette` / `.gpl` (voir le fichier de taches).
- Docking : composition en code uniquement, pas de wrapper XAML.
- WrapPanel : pas d'alignement par ligne. Canvas : pas de ZIndex.
- MessageBox : pas d'icone, pas de wrapper XAML, pas de file de boites (a la charge de l'hote).

## Reste a faire

Les travaux restants du theme sont suivis dans :
- `Docs/Tasks/graph-tasks.md`
- `Docs/Tasks/colorpicker-v3-tasks.md`
