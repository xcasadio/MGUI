# Architecture du rendu

## Objectif

Decrire l'etat actuel du sous-systeme de rendu de MGUI : separation des assemblies, contrats runtime et draw, hotes MonoGame, boucle d'update et pipeline de clipping composable.

## Portee

- Split des projets `MGUI.Rendering.Abstractions` / `MGUI.Shared` / `MGUI.MonoGame.Integration` / `MGUI.MonoGame.LegacyRenderer`.
- Contrats `IUIDesktopRuntime`, `IUIDrawTransaction`, `IUISurface`, `ITextEngine`, hotes `IRenderHost` et bootstrap backend.
- Pipeline de clipping : abstractions, resolution de strategie, backends scissor/stencil/mask, conventions de coordonnees, politique overlay.

Hors portee : le paint des shapes et brushes (`Docs/drawing-architecture.md`), le layout du texte (`Docs/text-architecture.md`) et le systeme d'animation, transform de rendu compris (`Docs/animation-architecture.md`). Guides pratiques : `Docs/monogame-host-integration-guide.md` (application MonoGame) et `Docs/custom-render-backend-integration.md` (moteur proprietaire).

## Vue d'ensemble

Principe directeur : `MGUI.Core` porte la logique UI et consomme uniquement des contrats partages ; le renderer MonoGame concret est un backend de reference choisi explicitement par l'application, pas le contrat implicite de la pile.

Chaine de dependances :

```
MGUI.Core ──> MGUI.Shared ──> MGUI.Rendering.Abstractions
   │                ▲
   └──> MGUI.MonoGame.Integration (couche de support MonoGame partagee)
                    ▲
        MGUI.MonoGame.LegacyRenderer (backend concret, sources liees depuis Integration)
                    ▲
        Application MonoGame (reference MGUI.Core + MGUI.MonoGame.LegacyRenderer)
```

`MGUI.FontStashSharp` est un moteur texte optionnel construit au-dessus de cette separation.

## Separation des assemblies

### `MGUI.Rendering.Abstractions`

Contrats backend-neutral sans aucune reference MonoGame : types texte partages (`FontSpec`, `GlyphMetrics`, `CustomFontStyles`) et handle d'image opaque `IUIImageResource` (`MGUI.Rendering.Abstractions/Assets/IUIImageResource.cs`).

### `MGUI.Shared`

Contrats et helpers partages entre le coeur UI et les backends :

- runtime desktop-facing `IUIDesktopRuntime` (`MGUI.Shared/Rendering/IUIDesktopRuntime.cs`) ;
- surfaces de draw `IUIDrawContext` / `IUIRenderContext` / `IUIDrawTransaction` (`IUIDrawTransaction` = `IUIRenderContext` + `IDisposable`) ;
- contrats texte `ITextMeasurementEngine`, `ITextDrawEngine`, `ITextEngine` (composite des deux) dans `MGUI.Shared/Text/Engines/` ;
- surface logique `IUISurface` et buffer opaque `IUIRenderTarget` (qui etend `IUIImageResource`) ;
- abstractions de clipping dans `MGUI.Shared/Rendering/Clipping/` (voir plus bas) ;
- input partage : `IRawInputSource`, `InputTracker`, `KeyboardTracker` (avec le puits `IKeyboardTextInputSink.QueueTextInput`).

`MGUI.Shared` n'est pas le proprietaire de compilation des implementations MonoGame concretes.

### `MGUI.Core`

Controles, layout, theming, styles, runtime XAML. Consomme les contrats de runtime, de texte et de draw. Pour la mesure du texte, le coeur consomme `ITextMeasurementEngine` (la propriete `TextEngine` du runtime) ; le draw texte passe par `DrawTextViaEngine` sur le contexte de draw.

`MGUI.Core` reference encore `MGUI.MonoGame.Integration` (pont assume, voir Limites connues). `MGDesktop` n'expose ni `Renderer` ni `FontManager` ; son seul constructeur est `MGDesktop(IUIDesktopRuntime)` (`MGUI.Core/UI/MGDesktop.cs`).

### `MGUI.MonoGame.Integration`

Couche de support MonoGame partagee entre le coeur UI, le texte optionnel et des backends possedes par le moteur. Compile notamment :

- `Rendering/RenderHost.cs` : `IRenderViewport`, `IObservableUpdate` (`PreviewUpdate` / `EndUpdate`), `IRenderHost` (= viewport + update + `IServiceProvider`) et `GameRenderHost<TObservableGame>` ;
- `Rendering/TextInputHost.cs` : interface opt-in `ITextInputHost` pour le cablage de la saisie texte native ;
- `Rendering/IMonoGameBackendContracts.cs` : `IMonoGameDesktopBackend` (= `IUIDesktopRuntime` + `Host` + `FontManager`) et `IMonoGameDrawContext` (= `IUIDrawTransaction` cote MonoGame) ;
- `Rendering/DrawContext.cs`, `Rendering/MonoGameRenderInterop.cs`, `Assets/MonoGameImageResource.cs`, `Text/FontManager.cs`.

Ce projet n'est pas le backend applicatif recommande : il exclut de sa propre compilation (`Compile Remove` dans le csproj) `MainRenderer`, `DrawTransaction`, `DelegateRenderHost`, `ClipManager`, `RenderTargetPool`, `View`, `BackBufferSurface`, `MonoGameRawInputSource`, `MonoGameBackendBootstrap` et les helpers GPU legacy.

### `MGUI.MonoGame.LegacyRenderer`

Le backend concret que les applications MonoGame referencent explicitement. Ce projet n'a aucune source propre : il compile par liens (`Compile Include` avec `Link`) les fichiers physiquement stockes sous `MGUI.MonoGame.Integration/` mais exclus de la compilation d'Integration :

- `MainRenderer` (implemente `IMonoGameDesktopBackend`), `DrawTransaction` (implemente `IMonoGameDrawContext`) ;
- `DelegateRenderHost`, `BackBufferSurface`, `View` (`UIView` cote backend), `RenderTargetPool` ;
- `Clipping/ClipManager` (backends scissor/stencil/mask) ;
- `MonoGameRawInputSource`, helpers (`ContentUtils`, `RenderUtils`, `TextureUtils`) ;
- point d'entree de composition `MonoGameBackendBootstrap` (namespace `MGUI.Backend.MonoGame`).

Note namespaces : pour raisons historiques, `MainRenderer`, `GameRenderHost<T>` et `DelegateRenderHost` vivent dans le namespace `MGUI.Shared.Rendering` bien que compiles dans Integration/LegacyRenderer ; le bootstrap et les contrats backend MonoGame vivent dans `MGUI.Backend.MonoGame`.

### `MGUI.FontStashSharp`

Moteur texte alternatif au-dessus des contrats partages et de la couche MonoGame. Aucune responsabilite de bootstrap.

### Dossier mort `MGUI.MonoGame/`

Le dossier `MGUI.MonoGame/` a la racine ne contient que `bin/` et `obj/` et n'est pas reference par `MGUI.sln`. C'est un vestige de l'ancien nom du projet, candidat a la suppression.

## Contrats runtime et boucle d'update

### `IUIDesktopRuntime`

Contrat consomme par `MGDesktop` :

```csharp
public interface IUIDesktopRuntime
{
    InputTracker Input { get; }
    string DefaultFontFamily { get; }
    IUISurface Surface { get; }
    IUIAssetProvider AssetProvider { get; }
    ITextMeasurementEngine TextEngine { get; set; }
    event EventHandler<EventArgs<ITextMeasurementEngine>> TextEngineChanged;
    event EventHandler<EventArgs> EndUpdate;
    UpdateBaseArgs UpdateArgs { get; }
    IUIDrawTransaction BeginDrawTransaction(DrawSettings Settings, bool DeferBegin);
    void RegisterView(IUIView View);
}
```

Ce contrat n'expose volontairement aucun `GraphicsDevice`, `SpriteBatch`, `PrimitiveBatch` ni `IRenderHost`, pour ne pas deriver vers un pseudo-contrat backend generique.

### `IMonoGameDesktopBackend`

Quand une application MonoGame a besoin du host concret ou du `FontManager`, le chemin sanctionne est le downcast du runtime :

```csharp
if (Desktop.Runtime is IMonoGameDesktopBackend backend && backend.Host is GameRenderHost<Game1> host) { ... }
```

C'est le pattern utilise par les samples (`MGUI.Samples/Dialogs/SampleHUD.xaml.cs`, `MGUI.Samples/Features/PerformanceTest.xaml.cs`).

### Hotes MonoGame

- `GameRenderHost<TObservableGame>` (`TObservableGame : Game, IObservableUpdate`) : relaie `PreviewUpdate` / `EndUpdate` du `Game`, implemente `ITextInputHost` (cablage automatique de la saisie texte native par le bootstrap) ; `Dispose()` desabonne tout.
- `DelegateRenderHost` : `GraphicsDevice` explicite + delegate de viewport + `IServiceProvider` optionnel ; l'appelant pilote `NotifyPreviewUpdate(TimeSpan)` / `NotifyEndUpdate()` autour de `desktop.Update()`. N'implemente pas `ITextInputHost` (cablage saisie manuel obligatoire, voir le guide host).

### Bootstrap et boucle

`MGUI.Backend.MonoGame.MonoGameBackendBootstrap.Create(host, rawInputSource = null)` construit un `MainRenderer` sur le host, attache le puits de saisie texte si `host is ITextInputHost`, et retourne `MonoGameBackendSession<THost> { Host, Renderer }`.

Boucle par frame :

1. le host emet `PreviewUpdate` ; `MainRenderer` reconstruit `UpdateArgs` (temps total, delta, etats bruts souris/clavier via `IRawInputSource`) et appelle `Input.Update(...)` ;
2. l'application appelle `desktop.Update()` ;
3. le host emet `EndUpdate` ; `MainRenderer` releve l'evenement `IUIDesktopRuntime.EndUpdate` consomme par `MGDesktop` pour ses finalisations de frame ;
4. draw : `desktop.Draw()` cree sa propre transaction via `BeginDrawTransaction(...)`, ou l'application appelle `MGDesktop.Draw(IUIDrawTransaction, float)` / `UIView.Draw(IUIDrawTransaction, float)` avec une transaction qu'elle possede.

### Surfaces

`IUISurface.GetBounds()` donne la zone logique ; `GetRenderTarget()` retourne `null` pour un rendu backbuffer direct ou un `IUIRenderTarget` opaque pour une surface offscreen. `UIView.Draw` route le rendu a travers cette seam ; les changements de cible passent par `IUIRenderContext.SetRenderTargetTemporary(...)`.

## Pipeline de clipping composable

Le clipping est un contrat logique, pas un effet de bord scissor code en dur. Quatre couches :

1. les elements UI declarent une intention via `ClipDefinition` ;
2. `ClipStrategyResolver` (`MGUI.Shared/Rendering/Clipping/ClipStrategyResolver.cs`) mappe l'intention sur un backend effectif selon `ClipBackendCapabilities` ;
3. `ClipManager` (`MGUI.MonoGame.Integration/Rendering/Clipping/ClipManager.cs`, compile dans LegacyRenderer) pousse et depile l'etat GPU ;
4. `DrawTransaction` garde coherents `SpriteBatch`, `PrimitiveBatch`, render targets et transforms a travers les transitions.

Transaction du backend MonoGame : un `MainRenderer` garde une seule `DrawTransaction`, creee au premier `BeginDrawTransaction` puis rearmee a chaque appel (ADR-0032). Une seule est ouverte a la fois : une seconde demande leve `InvalidOperationException`, et la transaction ne s'utilise plus apres son `Dispose`. Les changements temporaires (`SetDrawSettingsTemporary`, `SetRenderTargetTemporary`, `SetTransformTemporary`, `SetEffectTemporary`) rendent une poignee `DrawStateHandle` et n'allouent rien ; une transformation ou un effet dont la valeur ne change pas retrouve ses reglages derives (`DerivedDrawSettingsCache`, 32 entrees), une valeur nouvelle a chaque appel derive encore un `DrawSettings` (ADR-0031). `Dispose` rend au `GraphicsDevice` les cibles de rendu, le viewport, le rectangle de decoupage et les etats rasterizer, blend, depth-stencil et les samplers 0 a 2 que l'appelant avait a l'ouverture, y compris apres une exception (ADR-0069).

Un hôte qui est lui-même le `IUIDesktopRuntime` de ses bureaux crée le `MainRenderer` avec `MainRenderer.CreateForDrawingOnly` : transaction et ressources de dessin, sans abonnement à l'hôte ni lecture des entrées (`Input` et `RawInputSource` nuls, ADR-0073). Il donne au renderer le moteur de texte avec lequel il mesure.

Etat GPU du chemin primitives : `PrimitiveBatch.Begin` (MonoGame.Extended 6) assigne lui-meme le `BlendState` du device (`BlendState.NonPremultiplied` si aucun n'est fourni) et le restaure a `End`. `DrawTransaction.BeginDraw` lui transmet donc toujours le blend state resolu depuis `DrawSettings` ; l'extension `RenderUtils.Begin` rend ce parametre obligatoire. Sans lui, `BlendType.ColorWriteDisable` est perdu : la geometrie de clip stencil se peint en blanc par-dessus le contenu clippe, et les remplissages semi-transparents melangent en non premultiplie.

### Modele

Namespace `MGUI.Shared.Rendering.Clipping` (`ClipAbstractions.cs`) :

- `ClipKind` : `None`, `Rectangle`, `RoundedRectangle`, `ArbitraryGeometry` ;
- `ClipDefinition` : requete logique emise par la couche UI ; factories `ClipDefinition.None(...)`, `.Rectangle(...)`, `.RoundedRectangle(...)`, `.ArbitraryGeometry(...)` ; options `IntersectWithCurrentClip`, `ClipStrategyPreference`, `AllowRectangleFallback`, `DebugName` ;
- `ClipShape` : bounds, corner radius optionnel, geometrie optionnelle ;
- `ClipResolveResult` : clip demande, clip effectif, strategie choisie, info de fallback, profondeur stencil eventuelle ;
- `ClipHandle` : poignee `struct` a liberer (`using`) qui restaure l'etat precedent ; elle designe un emplacement du backend et une generation, donc une poignee gardee apres sa liberation ne libere rien (ADR-0031). `GenerationSlots<T>`, `ClipSlots` et `CallbackClipHandleOwner` aident un backend a tenir ses emplacements.

Les controles ne choisissent jamais scissor, stencil ou mask : ils retournent des definitions logiques.

### API sur `IUIRenderContext`

- `PushClipTemporary(ClipDefinition)` : chemin general, retourne un `ClipHandle` ;
- `PushRectangleClip(Rectangle?, bool intersect)` : chemin prefere pour les clips rectangulaires ;
- `ResolveClip(ClipDefinition)` : resolution sans push (diagnostic/inspection) ;
- `SetClipTargetTemporary(Rectangle?, bool intersect)` : shim de compatibilite rectangle-only, conserve pour la migration — le nouveau code doit preferer les deux premiers.

### Resolution de strategie

Mapping central de `ClipStrategyResolver` :

- `Rectangle` -> scissor ;
- `RoundedRectangle` -> stencil ;
- `ArbitraryGeometry` -> stencil ;
- `RoundedRectangle` / `ArbitraryGeometry` avec `AllowRectangleFallback` -> scissor (fallback grossier explicite) ;
- `RoundedRectangle` / `ArbitraryGeometry` quand le stencil n'est pas supporte -> mask.

### Backend scissor (fast path)

Les clips rectangulaires restent sur le scissor avec la semantique historique d'intersection des rectangles imbriques. C'est le cas commun et il reste bon marche.

### Backend stencil

Protocole increment-on-push / decrement-on-pop (`ClipManager.cs`) :

- premier push stencil sur une surface : `ClearStencil(0)`, puis ecriture profondeur 0 -> 1 ;
- clip enfant sous un parent de profondeur N : les pixels correspondants passent de N a N+1 ; le contenu du scope rend avec `DepthStencilType.StencilReadEqual` a la reference N+1 ;
- a la disposal du scope, la meme geometrie rend avec `DepthStencilType.StencilRestoreDecrement` a la reference N+1, ramenant les pixels a N.

Ce choix n'exige pas de valeurs compare/write separees, supporte l'imbrication avec une simple pile de profondeur, restaure la semantique parent a la disposal, et garde la possession du clip dans la couche rendering.

Profondeur maximale : 255 (buffer stencil 8 bits, `MaxStencilDepth` dans `ClipManager.cs`). Un depassement leve `InvalidOperationException` — prefere a un fallback silencieux car une imbrication excessive est un probleme d'architecture, pas un detail recuperable au draw.

Regles :

- ne jamais utiliser le stencil pour simplement peindre une forme arrondie ; uniquement pour contraindre les draws suivants par une region non rectangulaire ;
- les brushes ne sont pas stencil-aware ;
- `MGBorder` reutilise `MGBoxGeometry` pour decrire le clip de contenu arrondi (geometrie partagee avec le paint, responsabilites distinctes).

### Backend mask (fallback render target)

Pour les cas non rectangulaires quand le stencil n'est pas disponible : `ClipManager.PushMask` loue un render target temporaire poole par taille/format (`RentTemporaryRenderTarget` -> `RenderTargetLease`), alloue depuis les bounds transformes en espace render-target, dessine le contenu local dedans sous la transform active, puis composite le resultat. Cout et batching tres differents du stencil : ce chemin n'est volontairement pas le defaut.

### Conventions de coordonnees

Double convention simultanee :

- les bounds de clip rectangulaires sont exprimes en espace render-target (le scissor recoit des bounds deja transformes) ;
- les vertex de geometrie de clip restent dans l'espace de draw LOCAL de l'element ; la transform active de la `DrawTransaction` les mappe vers l'espace render-target — les clips stencil suivent donc automatiquement `RenderTransform`, `RenderScale` et les transforms parents ;
- les clips mask allouent leur render target temporaire depuis les bounds transformes, puis reutilisent la transform active pour y dessiner le contenu local.

`MGElement.Draw(...)` applique le transform de rendu de l'element AVANT de demander ses definitions de clip : la matrice locale (echelle d'etat de `RenderScale` autour du centre, puis `RenderTransform` autour de son origine, ADR-0006) est construite en espace ecran non scale et composee avant la transform courante (`Local * CurrentSettings.Transform`), qui porte deja `MGWindow.Scale` ; elle n'est poussee que si elle n'est pas l'identite, car tout `SetTransformTemporary` termine le batch courant (une coupure a l'entree, une a la sortie). Les elements rectangle-only utilisent le fast path des `TargetBounds` transformes (boite englobante de la transform), les geometries arrondies decrivent leurs vertex en espace local, et aucun controle n'a besoin de savoir quel backend resoudra son clip. Le hit-test inverse la meme matrice (`Docs/input-architecture.md`).

### Integration `MGElement` et politique overlay

Hooks sur `MGElement` (`MGUI.Core/UI/MGElement.cs`) :

- `GetSelfClipDefinition(...)` (internal virtual) : clip applique autour du dessin decoratif/self ;
- `GetContentsClipDefinition(...)` (internal virtual) : clip applique uniquement autour du contenu heberge ;
- `GetBorderBackedContentsClip(...)` (internal) : clip de contenu adosse au border, rectangle ou arrondi ;
- `CreateBorderBackedContentsClipDefinition(...)` (protected) : le meme clip sous forme de `ClipDefinition`, pour un controle qui le pousse lui-meme avec `PushClipTemporary` (le clip des pastilles de `MGGridColorPicker`).

Les deux hooks rendent un `ElementClipRequest` (`MGUI.Core/UI/Clipping/`, struct) : rien, un rectangle, ou une `ClipDefinition`. Un clip rectangulaire n'est jamais une `ClipDefinition` : `MGElement.Draw` le pousse avec `PushRectangleClip(bounds, true)`, qui resout au meme scissor (`ClipStrategyResolver` : `ClipKind.Rectangle` donne `ClipStrategy.Scissor`, bounds et intersection identiques) sans creer d'objet, quelles que soient les bounds. Un contenu defile pose ainsi deux clips par image a des bounds nouvelles sans allouer. Les clips arrondis et a geometrie restent des `ClipDefinition` poussees avec `PushClipTemporary`. Consequence pour le journal des appels de dessin : un clip rectangulaire d'element s'y lit `PushRectangleClip/2` (bounds, intersect) et ne porte plus de nom de debug ; l'affichage est inchange (ADR-0035).

Trois categories de visuels :

- visuels self (background, border, chrome, overlay brush par defaut) : dessines sous le clip SELF ;
- visuels de contenu (enfants heberges) : dessines sous le clip CONTENTS, pousse uniquement autour des enfants et dispose avant `DrawOverlayBrush(...)` — les overlays hover/pressed issus des background brushes suivent donc le clip self, jamais le clip contents ;
- overlays globaux (diagnostics, decorations de docking) : ignorent le clipping local — `MGDockPreviewOverlay` et `MGDockDropIndicators` (`MGUI.Core/UI/Docking/Controls/`) overrident `GetSelfClipDefinition` / `GetContentsClipDefinition` pour s'exclure (et `MGDockDropIndicators` met `ClipToBounds = false`) afin de pouvoir rendre hors des bounds locaux.

Cette politique garde le chrome des elements stable et empeche les clips de contenu de couper les visuels de focus ou de docking.

Adopteurs de `GetContentsClipDefinition` : `MGBorder` (contenu arrondi quand `ClipToBounds` et shape interne arrondie), `MGScrollViewer` (viewport rectangulaire via le contrat partage), `MGTextBox`.

### Migration et extension

Migrer un controle existant :

1. garder la logique de draw inchangee ;
2. deplacer l'intention de clip dans `GetSelfClipDefinition(...)` ou `GetContentsClipDefinition(...)` ;
3. retourner `ElementClipRequest.Rectangle(bounds)` pour un rectangle, ou `ElementClipRequest.FromDefinition(...)` avec `ClipDefinition.RoundedRectangle(...)` / `.ArbitraryGeometry(...)` (`ElementClipRequest.None` pour aucun clip) ;
4. supprimer tout scope de clip local qui n'existait que pour emuler la meme intention dans `Draw(...)`.

Ajouter un nouveau type de clip :

1. etendre `ClipKind` et `ClipDefinition` ;
2. apprendre a `ClipStrategyResolver` a choisir le backend effectif ;
3. implementer le push/pop dans `ClipManager` ;
4. laisser les controles ignorants du backend.

### Diagnostics

Chaque transaction de draw expose des compteurs (`MGUI.Shared/Rendering/Clipping/ClipDiagnostics.cs`) : nombre de clips scissor/stencil/mask, profondeur stencil maximale atteinte, nombre de locations et de reutilisations de render targets temporaires. `DrawTransaction.GetClipDiagnosticsDebugText()` fournit la chaine de debug.

### Choix de strategie

- rectangle quand des bounds axis-aligned suffisent ;
- rounded rectangle quand le contenu visible doit respecter des coins arrondis ;
- arbitrary geometry uniquement quand ni l'un ni l'autre ne decrit la region ;
- fallback rectangle uniquement quand l'appelant accepte un clip plus grossier.

### Invariants de design

- `VisualShape != ContentClipShape` par design : un chrome arrondi n'implique jamais automatiquement un clip de contenu arrondi. Restent volontairement rectangulaires (ou sans clip) : viewports de scroll, previews et drop indicators de docking, grips/handles de resize, adorners externes (ombre, glow), separateurs de tabs et de docking, overlays couvrant un rectangle logique. Ce sont des exceptions documentees, pas de la dette de migration.
- Le hit testing est decouple du modele de clip : par defaut il reste rectangle-based via `ActualLayoutBounds` (`MGElement.ContainsUnscaledInputPoint`, virtuel) ; `MGBoxShape.Contains(Vector2)` fournit un test analytique conscient de la forme, utilise uniquement par `MGBorder` quand `IsShapeAwareHitTestEnabled` est vrai (opt-in, false par defaut) ; tous les autres controles conservent leurs bounds rectangulaires. C'est un opt-in deliberate, pas de la dette de migration.
- Le clip de viewport rectangulaire de `MGScrollViewer` est architecturalement correct : un clip de contenu arrondi sur un host arrondi est un besoin distinct (optionnel, futur) du clipping de viewport.
- Architecture de paint des shapes et architecture de clip restent separees : le code shape decide comment dessiner le visuel, le code clip decide comment contraindre les draws suivants ; la geometrie arrondie partagee (`MGBoxGeometry`) peut etre reutilisee par les deux.

## Brancher un backend engine-owned

Un moteur proprietaire ne part pas de `MainRenderer` ni d'un host MonoGame : il implemente `IUIDesktopRuntime`, `IUISurface` (+ `IUIRenderTarget` opaque si offscreen), `IUIDrawTransaction` et `ITextEngine`, puis construit `MGDesktop` directement avec ce runtime. `IRenderHost` et `IRawInputSource` sont des adapters MonoGame, pas des prerequis.

Preuve executable dans le repo : `MGUI.Tests/Integration/EngineOwnedRenderingProofTests.cs` — un runtime non-MonoGame qui dessine shapes, texte et buffer offscreen a travers un vrai chemin `MGDesktop` / `UIView`, entierement sur les contrats partages.

Guide pas-a-pas : `Docs/custom-render-backend-integration.md`.

## Triangulation d'un polygone rempli

`MGUI.Shared.Rendering.PolygonTriangulator` (ADR-0038) triangule un polygone sans allouer : classe publique scellee, une instance par utilisateur (transaction de dessin, rendu du moteur), aucun etat statique, tampons qui grandissent jusqu'au plus grand polygone vu et ne retrecissent pas. Il porte l'algorithme de `Triangulator.Triangulate` de MonoGame.Extended 6.1.1 (decoupe d'oreilles) et rend les memes sommets ordonnes et les memes indices, entree par entree, y compris pour un polygone degenere dont le remplissage n'est que partiel ; un polygone convexe (aucun sommet reflexe) prend directement l'eventail que la decoupe d'origine produit. `Triangulate(Vector2[])` et `Triangulate(IReadOnlyList<Vector2>)` rendent le nombre de triangles ; `Vertices` et `Indices` sont lus en place et valent jusqu'a l'appel suivant de `Triangulate` sur la meme instance (ne pas garder un span au-dela). Il n'emploie que `Vector2` et des entiers : `MGUI.Shared` ne nomme toujours aucun type de backend. Les deux backends (`DrawTransaction` de MGUI et le rendu historique du moteur) l'emploient pour `FillPolygon` et pour `FillRectangle` en contexte primitives, a la place de `PrimitiveDrawing.DrawSolidPolygon` : ils gardent un triangulateur par transaction (ou par rendu), gardent le tableau de quatre sommets du rectangle, et envoient au `PrimitiveBatch` les sommets que `DrawSolidPolygon` envoyait (trois `AddVertex` par triangle, dans l'ordre des indices, meme somme `sommet + origine`). La garde d'un lot non pret (meme exception, meme message) et le polygone de deux sommets (delegue a `DrawSolidPolygon`, un contour) sont conserves ; un polygone nul ou vide leve toujours `ArgumentException`. `FillPolygonGpuTests` lit par reflexion le tampon prive du `PrimitiveBatch` (champs `_triangleVertices` et `_triangleVertsCount` de MonoGame.Extended 6.1.1) et prouve, sur tout le corpus de T1.1 et sur des rectangles, que les sommets (position avec Z, couleur, ordre) sont ceux de `DrawSolidPolygon`.

## Garde-fous : tests d'architecture

La frontiere est epinglee par des suites de tests dans `MGUI.Tests/Architecture/` qui ne doivent pas etre affaiblies : `RenderingBoundaryArchitectureTests`, `Phase4RenderingArchitectureTests`, `BackendProjectSplitTests`, `HostRuntimeContractTests`, `RenderContextTests`, `SurfaceAbstractionTests`, `AssetProviderTests`, `UIViewTests`, `ClipPipelineStrategyTests`, plus `MGUI.Tests/Integration/EngineOwnedRenderingProofTests`. Reintroduire des tokens `GraphicsDevice`, `SpriteBatch`, `PrimitiveBatch`, `Texture2D`, `RenderTarget2D`, `ContentManager` ou `MainRenderer` dans `MGUI.Shared` / `MGUI.Core` les fait echouer.

## Limites connues

- Les types de valeur MonoGame (`Color`, `Rectangle`, `Point`, `Vector2`, `Matrix`) restent volontairement toleres dans `MGUI.Core` et `MGUI.Shared` ; leur abstraction est explicitement hors perimetre.
- `MGUI.Core` reference encore `MGUI.MonoGame.Integration` (pont assume, epingle par les tests d'architecture).
- Aucun backend non-MonoGame de production n'est livre : la preuve de test retire l'ambiguite architecturale mais une integration Unity/Godot/Stride resterait un chantier distinct.
- Le shim `SetClipTargetTemporary` a encore des call sites legacy (`MGDesktop`, `MGContextMenu`, `MGRatingControl`) ; voir les taches.
- Profondeur stencil plafonnee a 255 ; le backend mask a un cout memoire/batching eleve et ne doit pas devenir un chemin chaud.
- Le dossier racine `MGUI.MonoGame/` est mort (bin/obj uniquement, hors solution).
- `FillPolygon` et `FillRectangle` en contexte primitives n'allouent plus rien dans les deux backends (0 octet sur 500 appels apres 500 de chauffe, GPU reel ; avant : 376 octets pour un triangle, 928 a 992 pour sept ou huit sommets, 3968 pour une ellipse de 32 segments, 552 pour un rectangle). La geometrie de clip triangulee des formes a remplissage par pinceau est traitee dans le point suivant sur `MGTriangulatedClipEntry`. Un polygone de deux sommets reste delegue a `DrawSolidPolygon` (un contour).
- `StrokePolygon` et `StrokeAndFillPolygon` n'allouent plus rien dans les deux backends quand les sommets arrivent en tableau ou en `IReadOnlyList` (0 octet sur 500 appels apres 500 de chauffe, GPU reel, contextes primitives et sprites, aretes centrees sur les sommets ou interieures, sens donne ou calcule ; avant : 280 octets pour des aretes centrees, 400 a 632 pour des aretes interieures au sens calcule en primitives, 48 a 632 en sprites). Les aretes sont parcourues par index (la derniere arete, du dernier sommet au premier, seulement au-dela de deux sommets, comme `SelectConsecutivePairs(true)`) et le sens est calcule par la meme somme, dans le meme ordre, que `Triangulator.DetermineWindingOrder` sur le polygone ferme. En sprites, `SpriteBatch.DrawPolygon` de MonoGame.Extended (qui n'alloue pas, ne modifie pas son polygone et ne le garde pas) recoit le polygone de l'appelant, ou une vue de ce polygone dans l'ordre inverse (`ReversedPolygonView`, un objet garde par la transaction ou par le rendu du moteur) quand le polygone n'est pas dans le bon sens. Un `IEnumerable` qui n'est pas une `IReadOnlyList` garde sa copie (`ToList()`). Les sommets envoyes au lot et les pixels sont inchanges (comparaison bit a bit contre l'ancien algorithme sur tout le corpus de polygones, et empreintes figees sur l'ancien code).
- `MGEllipse`, `MGPolygon` et `MGPathLite` ne recreent plus la geometrie de clip triangulee ni le `ClipDefinition` de leurs clips a chaque dessin (0 octet sur 500 images apres 500 de chauffe, au repos et avec une opacite animee a chaque image ; avant : 4392 octets par clip et par image pour une ellipse de 32 segments, 1152 pour le polygone et le chemin de sept sommets, 1136 pour les deux triangles d'un chemin a deux figures, dont 48 octets de formatage du nom du clip, plus 4872 octets a la premiere image mesuree). Chaque forme garde une entree `MGTriangulatedClipEntry` (fichier `MGVectorShapeHelper.cs`) PAR USAGE : une pour le remplissage par pinceau (`.Fill`), une pour son propre clip (`.Self`, `ClipToBounds`), et pour `MGPathLite` une par figure fermee remplie plus celle du clip propre. Une entree garde sa definition tant que la reference du tableau de sommets source (une forme remplace ce tableau quand sa geometrie change et ne l'ecrit jamais en place), la translation et les bornes de la cible du clip sont les memes ; des qu'un des trois change elle construit une definition NEUVE, jamais reecrite en place, car le pipeline de clips garde une definition de son `Push` a son `Pop` (un clip stencil redessine sa geometrie a la liberation, l'emplacement de tout clip garde sa resolution, donc sa definition, jusqu'a la liberation). Personne ne garde ni ne compare une definition au-dela de ce couple Push/Pop (`ClipManager` de MGUI, `CasaClipManager` et les executeurs stencil et masque du moteur ne lisent que `Shape.Geometry` et `Shape.Bounds`, aucun cache par nom ou par reference). La triangulation passe par `PolygonTriangulator` (ADR-0038, une instance par entree, ses spans copies dans des tableaux propres a la definition) et rend les sommets et indices de `CreateTriangulatedClipGeometry`, qui reste inchangee (comparaison bit a bit sur tout le corpus de polygones) ; les noms des clips sont construits une fois. Une forme qui se deplace ou change de taille a chaque image reconstruit ses definitions (operation ponctuelle, hors cible) : 760 octets par image pour une ellipse de 32 segments et 264 pour le polygone ou le chemin de sept sommets, avec un remplissage par pinceau et un clip propre (avant : 8794 et 2314). Preuves : `ShapeClipGeometryTests` (journaux de dessin et sommets figes sur l'ancien code a travers une suite d'etats, geometrie egale a celle d'un `CreateTriangulatedClipGeometry` neuf apres chaque changement, definitions gardees au repos) et `ShapeDrawAllocationTests`. Constat laisse tel quel : `MGEllipse` ne recalcule pas ses sommets quand `StrokeThickness` ou `Stroke` change (le tampon n'est invalide que par `Width`, `Height` et `SegmentCount`) ; la geometrie de clip suit ces sommets, donc rien ne change pour le clip.

## Reste a faire

Les taches de migration du pipeline de clipping (ancien fichier `Docs/Tasks/rendering-tasks.md`) sont toutes livrees et le fichier a ete retire ; l'etat courant est celui decrit dans ce document.
