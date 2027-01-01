using FontStashSharp;
using MGUI.Core.Tooling;
using MGUI.Core.UI;
using MGUI.Core.UI.Brushes.FillBrushes;
using MGUI.FontStashSharp;
using MGUI.Backend.MonoGame;
using MGUI.Shared.Helpers;
using MGUI.Shared.Input.Keyboard;
using MGUI.Shared.Rendering;
using MGUI.Shared.Text;
using MGUI.Shared.Text.Engines;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using System;
using System.Diagnostics;
using System.IO;
using MGUI.Shared.Input;

namespace MGUI.Samples
{
    public class Game1 : Game, IObservableUpdate
    {
        private GraphicsDeviceManager _graphics;
        private SpriteBatch _spriteBatch;

        private IMonoGameDesktopBackend MGUIRenderer { get; set; }
        private MGDesktop Desktop { get; set; }

        private KeyboardState _prevKeyboardState;

        //  IObservableUpdate implementation
        public event EventHandler<TimeSpan> PreviewUpdate;
        public event EventHandler<EventArgs> EndUpdate;

        public Game1()
        {
            _graphics = new GraphicsDeviceManager(this);
            //  The rounded clips of the UI need a stencil buffer.
            _graphics.PreferredDepthStencilFormat = DepthFormat.Depth24Stencil8;
            Content.RootDirectory = "Content";
            IsMouseVisible = true;
            Window.AllowUserResizing = true;
        }

        protected override void Initialize()
        {
            _graphics.PreferredBackBufferWidth = 1600;
            _graphics.PreferredBackBufferHeight = 900;
            _graphics.ApplyChanges();

            _spriteBatch = new SpriteBatch(GraphicsDevice);

            MonoGameBackendSession<GameRenderHost<Game1>> backend = MonoGameBackendBootstrap.Create(
                new GameRenderHost<Game1>(this));
            MGUIRenderer = backend.Renderer;
            //  Wrapped so MGImage.SourceName can additionally resolve the "BoundImages" sample's own host-resolved
            //  and animated sprite names (ADR-0016); every other member forwards to the real backend unchanged
            //  (see HostRuntimeContractTests.Repo_ShowsBothHistoricAndDelegateHostBootstrapPaths, which pins the
            //  line below: MGUIRenderer itself is reassigned first so that line's own text stays exact).
            MGUIRenderer = new Features.BoundImagesRuntime(MGUIRenderer);
            Desktop = new MGDesktop((IUIDesktopRuntime)MGUIRenderer);
            Desktop.LoadDefaultResources();
            SampleIcons.Register(Desktop);

            InitializeTextEngines();

            //  This is a dialog with toggle buttons to launch other dialogs
            Compendium Compendium = new(Content, Desktop);
            Compendium.Show();

            base.Initialize();
        }

        /// <summary>Default SpriteFont backend (Press F1 to toggle the active text-rendering engine)</summary>
        private SpriteFontTextEngine SpriteFontEngine;
        /// <summary>Optional FontStashSharp backend. (Press F1 to toggle the active text-rendering engine)</summary>
        private FontStashSharpTextEngine FontStashSharpEngine;

        private void InitializeTextEngines()
        {
            //  You only need 1 textengine, but this sample project creates multiple engines
            //  that you can toggle between by pressing F1 for demonstration purposes

            SpriteFontEngine = new SpriteFontTextEngine(MGUIRenderer.FontManager);

            //  Initialize the FontStashSharp text engine
            try
            {
                string ttfDir = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, @"Content\Fonts\ttf"));

                FontStashSharpEngine = new FontStashSharpTextEngine();

                //  For each font you want to use:
                //  1. Read the bytes data from the .ttf file
                //  2. Create a FontSystem and add the data to the system
                //  3. Add the FontSystem to the engine (be sure to use the AddFontSystem method overload that takes in the byte[] data)

                const string FamilyName = "Sans";

                byte[] sansBytes = File.ReadAllBytes(Path.Combine(ttfDir, "LiberationSans-Regular.ttf"));
                FontSystem sansNormal = new FontSystem();
                sansNormal.AddFont(sansBytes);
                FontStashSharpEngine.AddFontSystem(FamilyName, CustomFontStyles.Normal, sansNormal, sansBytes);

                FontSystem sansBold = new FontSystem();
                sansBold.AddFont(File.ReadAllBytes(Path.Combine(ttfDir, "LiberationSans-Bold.ttf")));
                FontStashSharpEngine.AddFontSystem(FamilyName, CustomFontStyles.Bold, sansBold);

                FontSystem sansItalic = new FontSystem();
                sansItalic.AddFont(File.ReadAllBytes(Path.Combine(ttfDir, "LiberationSans-Italic.ttf")));
                FontStashSharpEngine.AddFontSystem(FamilyName, CustomFontStyles.Italic, sansItalic);

                // Calibrate per-size advance widths to match SpriteFontTextEngine exactly.
                // Must be called after FontSizeScale is set (via AddFontSystem overload above).
                FontStashSharpEngine.MatchSpriteFontSizing(MGUIRenderer.FontManager);
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"FSS engine init failed: {ex.Message}");
                FontStashSharpEngine = null;
            }

            Desktop.TextEngine = SpriteFontEngine;
        }

        /// <summary>Toggles the active text rendering engine between <see cref="SpriteFontTextEngine"/> and <see cref="FontStashSharpTextEngine"/></summary>
        public void ToggleActiveTextEngine()
        {
            if (FontStashSharpEngine == null)
            {
                return;
            }

            ITextMeasurementEngine CurrentEngine = Desktop.TextEngine;
            ITextMeasurementEngine NewEngine = CurrentEngine is SpriteFontTextEngine ? FontStashSharpEngine : SpriteFontEngine;
            Desktop.TextEngine = NewEngine;
            Debug.WriteLine($"[TextEngine] switched to {Desktop.TextEngine.GetType().Name}");
        }

        protected override void LoadContent()
        {
            _spriteBatch = new SpriteBatch(GraphicsDevice);
        }

        protected override void Update(GameTime gameTime)
        {
            PreviewUpdate?.Invoke(this, gameTime.TotalGameTime);

            //  F1 toggles between SpriteFontTextEngine and FontStashSharpTextEngine
            KeyboardState ks = Keyboard.GetState();
            if (ks.IsKeyDown(Keys.F1) && !_prevKeyboardState.IsKeyDown(Keys.F1))
            {
                ToggleActiveTextEngine();
            }

            if (ks.IsKeyDown(Keys.F2) && !_prevKeyboardState.IsKeyDown(Keys.F2))
            {
                string artifact = UIToolingService.RenderDesktopSnapshot(UIToolingService.CaptureDesktopSnapshot(Desktop));
                Debug.WriteLine("[Diagnostics]\n" + artifact);
            }

            _prevKeyboardState = ks;

            Desktop.Update();

            // TODO: Add your update logic here

            base.Update(gameTime);

            EndUpdate?.Invoke(this, EventArgs.Empty);
        }

        protected override void Draw(GameTime gameTime)
        {
            GraphicsDevice.Clear(Color.CornflowerBlue);

            // TODO: Add your drawing code here

            Desktop.Draw();
            base.Draw(gameTime);
        }
    }
}