using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using Xunit;
using Xunit.Abstractions;

namespace MGUI.Tests.Integration;

/// <summary>
/// Regression test of the USER object leak of the GPU test host (CasaEngine ADR-0390, MGUI ADR-0049): once the GPU test
/// thread owns its SDL window, the USER objects of the test process must stay bounded. <see cref="GpuDeviceHost"/> has two
/// barriers: it turns SDL's raw-input joystick driver off, and its thread processes the events of the window. With both
/// off the objects grow by about 1 300 per second on a machine with a HID game device; with the driver on, they still
/// grow while a work item keeps the thread busy.
/// </summary>
[Collection(GpuDeviceCollection.Name)]
public class GpuDeviceHostResourceTests
{
    private const uint UserObjects = 1;
    private const int WindowMilliseconds = 1000;
    private const int MaximumGrowth = 200;

    private readonly ITestOutputHelper _output;

    public GpuDeviceHostResourceTests(ITestOutputHelper output)
    {
        _output = output;
    }

    [GpuFact]
    public void IdleGpuThread_DoesNotGrowTheUserObjectsOfTheProcess()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        AssertBoundedGrowth("while the GPU test thread was idle", () => Thread.Sleep(WindowMilliseconds));
    }

    [GpuFact]
    public void BusyGpuThread_DoesNotGrowTheUserObjectsOfTheProcess()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        // A work item that keeps the thread away from its event pump, like a long rendering test does.
        AssertBoundedGrowth("while one work item kept the GPU test thread busy", () => GpuDeviceHost.Instance.Invoke(() => Thread.Sleep(WindowMilliseconds)));
    }

    private void AssertBoundedGrowth(string situation, Action window)
    {
        // Makes sure the device, hence the window, exists before the first reading.
        GpuDeviceHost.Instance.Invoke(() => Assert.NotNull(GpuDeviceHost.Instance.GraphicsDevice));

        IntPtr process = Process.GetCurrentProcess().Handle;
        uint before = GetGuiResources(process, UserObjects);
        window();
        uint after = GetGuiResources(process, UserObjects);

        _output.WriteLine($"USER objects: {before} before, {after} after {WindowMilliseconds} ms {situation}");
        Assert.True((long)after - before < MaximumGrowth,
            $"The USER objects of the test process grew from {before} to {after} in {WindowMilliseconds} ms {situation}.");
    }

    [DllImport("user32.dll")]
    private static extern uint GetGuiResources(IntPtr process, uint flags);
}
