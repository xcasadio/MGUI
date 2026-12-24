using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Threading.Tasks;
using MGUI.Shared.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;
using Xunit.Abstractions;
using Xunit.Sdk;

namespace MGUI.Tests.Integration;

/// <summary>Minimal, non-visible <see cref="Game"/> used only to obtain a real, GPU-backed <see cref="GraphicsDevice"/>.<para/>
/// Constructing a <see cref="GraphicsDeviceManager"/> and calling <see cref="Game.RunOneFrame"/> is enough to create the
/// device (<c>Game.DoInitialize</c> calls <c>IGraphicsDeviceManager.CreateDevice()</c> before <c>Initialize()</c> runs) without
/// ever showing the window: MonoGame's SDL platform only calls <c>Sdl.Window.Show</c> from <c>RunLoop()</c>, which backs
/// <see cref="Game.Run()"/>, not <see cref="Game.RunOneFrame"/>. The window itself is still created (hidden) by the
/// <c>SdlGamePlatform</c>/<c>SdlGameWindow</c> constructors, which is unavoidable - MonoGame's device creation is wired
/// through the platform's window handle.</summary>
internal sealed class HeadlessGame : Game, IObservableUpdate
{
    public GraphicsDeviceManager Gdm { get; }

    // IObservableUpdate: required by GameRenderHost<T>/MainRenderer, but never raised - these GPU tests draw directly
    // through DrawTransaction and don't need MainRenderer's input/update pipeline.
    public event EventHandler<TimeSpan> PreviewUpdate;
    public event EventHandler<EventArgs> EndUpdate;

    public HeadlessGame()
    {
        Gdm = new GraphicsDeviceManager(this)
        {
            PreferredBackBufferWidth = 128,
            PreferredBackBufferHeight = 128,
            PreferredDepthStencilFormat = DepthFormat.Depth24Stencil8,
            SynchronizeWithVerticalRetrace = false,
        };
        Content.RootDirectory = "Content";
        IsFixedTimeStep = false;
    }
}

/// <summary>Owns the single dedicated thread that every real-GPU regression test in <see cref="MGUI.Tests"/> must use.<para/>
/// MonoGame's internal <c>Microsoft.Xna.Framework.Threading</c> helper records
/// whichever thread first touches it - lazily, in a static constructor - as "the UI thread", and
/// <c>GraphicsDevice.PlatformBeginApplyState</c> (invoked on every draw call) calls <c>Threading.EnsureUIThread()</c>, throwing
/// on any other thread. There is no pump running <c>Threading.Run()</c> in this test host (that only happens inside
/// <c>SdlGamePlatform.RunLoop</c>, which we never enter - see <see cref="HeadlessGame"/>), so <c>Threading.BlockOnUIThread</c>
/// would simply deadlock if some GPU work ever ran on a different thread than the one that first touched MonoGame.<para/>
/// The fix is architectural rather than defensive: dedicate one long-lived background thread to ALL MonoGame work (device
/// creation, drawing, GetData, disposal) and never let any other thread touch a MonoGame type, so this thread is
/// guaranteed to be the one MonoGame recorded as its UI thread for the lifetime of the test process - regardless of which
/// thread xunit happens to run a given test on.<para/>
/// The same thread processes the events of the SDL window it owns, after each work item and while idle, and the host turns
/// SDL's raw-input joystick driver off: without these two barriers the USER objects of the test process grow by about 1 300
/// per second, up to the Windows quota of 10 000 (CasaEngine ADR-0390, MGUI ADR-0049).</summary>
internal sealed class GpuDeviceHost
{
    public static readonly GpuDeviceHost Instance = new();

    private readonly BlockingCollection<Action> _work = new();
    private readonly Thread _thread;
    private readonly Lazy<MissingDevice> _probe;

    private const int IdlePumpIntervalMilliseconds = 20;
    private const int ExitTimeoutMilliseconds = 2000;

    private HeadlessGame _game;
    private Func<int> _pumpSdlEvents;

    private GpuDeviceHost()
    {
        // SDL's raw-input joystick driver makes Windows queue one input handle per report of every HID game device to the
        // thread that owns the SDL window. A test never reads a physical device, and a work item that keeps this thread busy
        // delays PumpSdlEvents: with the driver on, the USER objects of the process still grow during a long work item.
        // SDL reads the hint from the environment when it starts.
        Environment.SetEnvironmentVariable("SDL_JOYSTICK_RAWINPUT", "0");

        _thread = new Thread(RunLoop) { IsBackground = true, Name = "MGUI-GPU-Test-Thread" };
        _thread.Start();
        _probe = new Lazy<MissingDevice>(Probe, LazyThreadSafetyMode.ExecutionAndPublication);
        AppDomain.CurrentDomain.ProcessExit += OnProcessExit;
    }

    /// <summary>Closes the work queue so that the GPU thread disposes the game, its device and its window, and waits for it,
    /// but never longer than <see cref="ExitTimeoutMilliseconds"/>: the exit of the test process must not hang on it.</summary>
    private void OnProcessExit(object sender, EventArgs e)
    {
        _work.CompleteAdding();
        _thread.Join(ExitTimeoutMilliseconds);
    }

    /// <summary>True if a real <see cref="GraphicsDevice"/> could be created in this process. Probed exactly once, lazily,
    /// the first time this - or <see cref="MissingDevice"/> - is read: that read creates the game, its SDL window and the
    /// device. Test discovery must never read it, or every test process would own a window, even one that runs no GPU test.</summary>
    public bool IsAvailable => _probe.Value == null;

    /// <summary>Null when <see cref="IsAvailable"/>; otherwise why the device could not be created.</summary>
    public MissingDevice MissingDevice => _probe.Value;

    /// <summary>The real <see cref="GraphicsDevice"/> backing every GPU test in this process. Only valid to use from
    /// inside an <see cref="Invoke"/> callback (i.e. on <see cref="_thread"/>).</summary>
    public GraphicsDevice GraphicsDevice => _game.GraphicsDevice;

    /// <summary>The <see cref="HeadlessGame"/> backing <see cref="GraphicsDevice"/>. Only valid to use from inside an
    /// <see cref="Invoke"/> callback (i.e. on <see cref="_thread"/>).</summary>
    public HeadlessGame Game => _game;

    private MissingDevice Probe()
    {
        try
        {
            InvokeOnGpuThread(() =>
            {
                _game = new HeadlessGame();
                _game.RunOneFrame();
                if (_game.GraphicsDevice == null)
                {
                    throw new InvalidOperationException($"{nameof(HeadlessGame)}.{nameof(HeadlessGame.GraphicsDevice)} was still null after {nameof(Game.RunOneFrame)}().");
                }
            });
            return null;
        }
        catch (Exception ex)
        {
            return MissingDevice.After(ex);
        }
    }

    /// <summary>Runs <paramref name="action"/> on the dedicated GPU thread and blocks the caller until it completes,
    /// re-throwing any exception on the calling thread. Safe to call from any thread except the dedicated one itself. The
    /// first call creates the device; it throws when none can be created.</summary>
    public void Invoke(Action action)
    {
        ArgumentNullException.ThrowIfNull(action);

        if (!IsAvailable)
        {
            throw new InvalidOperationException(MissingDevice.SkipReason);
        }

        InvokeOnGpuThread(action);
    }

    private void InvokeOnGpuThread(Action action)
    {

        ExceptionDispatchInfo capturedError = null;
        using ManualResetEventSlim done = new(false);

        _work.Add(() =>
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                capturedError = ExceptionDispatchInfo.Capture(ex);
            }
            finally
            {
                done.Set();
            }
        });

        done.Wait();
        capturedError?.Throw();
    }

    /// <summary>Runs <paramref name="func"/> on the dedicated GPU thread and returns its result on the caller.</summary>
    public T Invoke<T>(Func<T> func)
    {
        ArgumentNullException.ThrowIfNull(func);
        T result = default;
        Invoke(() => { result = func(); });
        return result;
    }

    private void RunLoop()
    {
        while (!_work.IsCompleted)
        {
            if (_work.TryTake(out Action action, IdlePumpIntervalMilliseconds))
            {
                action();
            }

            PumpSdlEvents();
        }

        // The queue was closed by OnProcessExit: the game is disposed on the thread that created it.
        _game?.Dispose();
        _game = null;
    }

    /// <summary>Processes the Windows messages of the SDL window this thread owns. <c>RunOneFrame()</c> never enters
    /// MonoGame's run loop, so nothing else does it, and unprocessed input messages each hold a USER object of the test
    /// process, whose quota of 10 000 takes the Windows shell down when it is reached.</summary>
    private void PumpSdlEvents()
    {
        if (_game == null)
        {
            return;
        }

        _pumpSdlEvents ??= ResolveSdlEventPump();
        _pumpSdlEvents();
    }

    // MonoGame 3.8.5.1 keeps SDL_PumpEvents in a static delegate field of its internal Sdl type; its delegate returns an int.
    private static Func<int> ResolveSdlEventPump()
    {
        var pump = typeof(Game).Assembly
            .GetType("Sdl", throwOnError: true)
            .GetField("PumpEvents", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)
            ?.GetValue(null) as Delegate
            ?? throw new InvalidOperationException("MonoGame's Sdl.PumpEvents was not found: the GPU test thread cannot process the events of its window.");
        return (Func<int>)Delegate.CreateDelegate(typeof(Func<int>), pump, pump.GetType().GetMethod("Invoke")!);
    }
}

/// <summary>Like <see cref="FactAttribute"/>, but automatically skips (rather than fails or errors) when no real
/// <see cref="GraphicsDevice"/> can be created in this process - e.g. a headless CI agent with no GPU/display. The device is
/// probed when the test runs, not when the attribute is built: xunit builds every attribute during discovery, in every
/// test process.</summary>
[XunitTestCaseDiscoverer("MGUI.Tests.Integration.GpuFactDiscoverer", "MGUI.Tests")]
public sealed class GpuFactAttribute : FactAttribute
{
}

/// <summary>All real-GPU tests share one <see cref="GraphicsDevice"/> and one dedicated thread (<see cref="GpuDeviceHost"/>),
/// so they must not run concurrently with each other (xunit runs collections concurrently by default).</summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class GpuDeviceCollection
{
    public const string Name = "MGUI real-GPU rendering";
}

/// <summary>Like <see cref="GpuFactAttribute"/>, for a <see cref="TheoryAttribute"/>.</summary>
[XunitTestCaseDiscoverer("MGUI.Tests.Integration.GpuTheoryDiscoverer", "MGUI.Tests")]
public sealed class GpuTheoryAttribute : TheoryAttribute
{
}

/// <summary>Builds the test case of a <see cref="GpuFactAttribute"/>.</summary>
public sealed class GpuFactDiscoverer : FactDiscoverer
{
    public GpuFactDiscoverer(IMessageSink diagnosticMessageSink)
        : base(diagnosticMessageSink)
    {
    }

    protected override IXunitTestCase CreateTestCase(ITestFrameworkDiscoveryOptions discoveryOptions, ITestMethod testMethod, IAttributeInfo factAttribute)
    {
        return new GpuTestCase(DiagnosticMessageSink, discoveryOptions.MethodDisplayOrDefault(), discoveryOptions.MethodDisplayOptionsOrDefault(), testMethod);
    }
}

/// <summary>Builds the test cases of a <see cref="GpuTheoryAttribute"/>.</summary>
public sealed class GpuTheoryDiscoverer : TheoryDiscoverer
{
    public GpuTheoryDiscoverer(IMessageSink diagnosticMessageSink)
        : base(diagnosticMessageSink)
    {
    }

    protected override IEnumerable<IXunitTestCase> CreateTestCasesForDataRow(ITestFrameworkDiscoveryOptions discoveryOptions, ITestMethod testMethod, IAttributeInfo theoryAttribute, object[] dataRow)
    {
        yield return new GpuTestCase(DiagnosticMessageSink, discoveryOptions.MethodDisplayOrDefault(), discoveryOptions.MethodDisplayOptionsOrDefault(), testMethod, dataRow);
    }

    protected override IEnumerable<IXunitTestCase> CreateTestCasesForTheory(ITestFrameworkDiscoveryOptions discoveryOptions, ITestMethod testMethod, IAttributeInfo theoryAttribute)
    {
        yield return new GpuTheoryTestCase(DiagnosticMessageSink, discoveryOptions.MethodDisplayOrDefault(), discoveryOptions.MethodDisplayOptionsOrDefault(), testMethod);
    }
}

/// <summary>The categories every GPU test carries, so that <c>dotnet test --filter "Category!=Graphics"</c> leaves them out
/// and <c>--filter "Category=Graphics"</c> runs them alone. Both name the same tests today: the only native window of the
/// tests is the one of <see cref="GpuDeviceHost"/>.</summary>
internal static class GpuTestTraits
{
    public const string Category = "Category";
    public const string Graphics = "Graphics";
    public const string NativeWindow = "NativeWindow";

    public static void AddTo(Dictionary<string, List<string>> traits)
    {
        if (!traits.TryGetValue(Category, out List<string> values))
        {
            values = new List<string>();
            traits[Category] = values;
        }

        values.Add(Graphics);
        values.Add(NativeWindow);
    }
}

/// <summary>Reports a GPU test case as one skipped test whose displayed name carries the cause. The name is composed when the
/// test runs: the discovered name, the full name used by the filters and the identifier of the test case do not change.</summary>
internal static class GpuTestSkip
{
    public static Task<RunSummary> ReportAsync(XunitTestCase testCase, MissingDevice missing, object[] constructorArguments, IMessageBus messageBus, ExceptionAggregator aggregator, CancellationTokenSource cancellationTokenSource)
    {
        return new XunitTestCaseRunner(testCase, missing.NameSkippedTest(testCase.DisplayName), missing.SkipReason, constructorArguments, testCase.TestMethodArguments, messageBus, aggregator, cancellationTokenSource).RunAsync();
    }
}

/// <summary>A test case that creates the device when it runs and reports itself skipped when there is none.</summary>
public sealed class GpuTestCase : XunitTestCase
{
    [Obsolete("Called by the de-serializer; should only be called by deriving classes for de-serialization purposes")]
    public GpuTestCase()
    {
    }

    public GpuTestCase(IMessageSink diagnosticMessageSink, TestMethodDisplay defaultMethodDisplay, TestMethodDisplayOptions defaultMethodDisplayOptions, ITestMethod testMethod, object[] testMethodArguments = null)
        : base(diagnosticMessageSink, defaultMethodDisplay, defaultMethodDisplayOptions, testMethod, testMethodArguments)
    {
    }

    protected override void Initialize()
    {
        base.Initialize();
        GpuTestTraits.AddTo(Traits);
    }

    public override Task<RunSummary> RunAsync(IMessageSink diagnosticMessageSink, IMessageBus messageBus, object[] constructorArguments, ExceptionAggregator aggregator, CancellationTokenSource cancellationTokenSource)
    {
        if (string.IsNullOrEmpty(SkipReason) && GpuDeviceHost.Instance.MissingDevice is { } missing)
        {
            return GpuTestSkip.ReportAsync(this, missing, constructorArguments, messageBus, aggregator, cancellationTokenSource);
        }

        return base.RunAsync(diagnosticMessageSink, messageBus, constructorArguments, aggregator, cancellationTokenSource);
    }
}

/// <summary>Like <see cref="GpuTestCase"/>, for a theory whose data rows are enumerated when it runs.</summary>
public sealed class GpuTheoryTestCase : XunitTheoryTestCase
{
    [Obsolete("Called by the de-serializer; should only be called by deriving classes for de-serialization purposes")]
    public GpuTheoryTestCase()
    {
    }

    public GpuTheoryTestCase(IMessageSink diagnosticMessageSink, TestMethodDisplay defaultMethodDisplay, TestMethodDisplayOptions defaultMethodDisplayOptions, ITestMethod testMethod)
        : base(diagnosticMessageSink, defaultMethodDisplay, defaultMethodDisplayOptions, testMethod)
    {
    }

    protected override void Initialize()
    {
        base.Initialize();
        GpuTestTraits.AddTo(Traits);
    }

    public override Task<RunSummary> RunAsync(IMessageSink diagnosticMessageSink, IMessageBus messageBus, object[] constructorArguments, ExceptionAggregator aggregator, CancellationTokenSource cancellationTokenSource)
    {
        if (GpuDeviceHost.Instance.MissingDevice is { } missing)
        {
            // The theory runner enumerates the data rows before it looks at a skip reason: report the whole theory as one skipped test.
            return GpuTestSkip.ReportAsync(this, missing, constructorArguments, messageBus, aggregator, cancellationTokenSource);
        }

        return base.RunAsync(diagnosticMessageSink, messageBus, constructorArguments, aggregator, cancellationTokenSource);
    }
}
