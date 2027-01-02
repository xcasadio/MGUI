using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using MGUI.Core.UI.Graph;
using MGUI.Core.UI.Shapes;
using MGUI.Shared.Rendering;
using Microsoft.Xna.Framework;
using Xunit;

namespace MGUI.Tests.Graph;

[CollectionDefinition(nameof(GraphDrawCostTests), DisableParallelization = true)]
public class GraphDrawCostCollection;

/// <summary>What drawing a graph costs: nothing allocated while it is at rest, and a geometry cache that stays bounded while
/// the view moves.</summary>
// The geometry cache is shared by the whole process, and a view that moves empties it: a test that counts the bytes of a
// draw at the same time would see that draw build its geometry again.
[Collection(nameof(GraphDrawCostTests))]
public class GraphDrawCostTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(30)]
    [InlineData(60)]
    public void AGraphAtRest_IsDrawnWithoutAllocation(int nodes)
    {
        Scene scene = new(nodes);
        scene.Draw(5);

        long before = AllocationWindow.Start();
        scene.Draw(100);

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        Assert.True(scene.Transaction.CallCount > 0);
    }

    // The key of a cached geometry holds its position: every step of a pan adds entries.
    [Fact]
    public void AViewThatMoves_DoesNotGrowTheGeometryCacheWithoutEnd()
    {
        Scene scene = new(60);

        for (int i = 0; i < 200; i++)
        {
            scene.Pan(new Vector2(-i, -i));
        }

        Assert.InRange(MGBoxGeometryBuilder.CachedGeometryCount, 1, 4096);
    }

    private sealed class Scene
    {
        private readonly MGDesktop _desktop;
        private readonly MGGraphView _view;

        public NonRecordingDrawTransaction Transaction { get; }

        public Scene(int nodes)
        {
            GraphTestRuntime runtime = new(new Rectangle(0, 0, 1600, 900));
            _desktop = new MGDesktop(runtime);
            MGWindow window = new(_desktop, 0, 0, 1600, 900);
            _view = new MGGraphView(window);
            window.SetContent(_view);
            _desktop.Windows.Add(window);
            for (int i = 0; i < nodes; i++)
            {
                _view.Document.AddNode(Guid.NewGuid(), "Value", "Node " + i, new Vector2(20 + i % 8 * 190, 20 + i / 8 * 110));
            }

            _view.SynchronizeDocument();
            _desktop.Update();
            Transaction = new NonRecordingDrawTransaction(runtime, DrawSettings.Default);
        }

        public void Draw(int times)
        {
            for (int i = 0; i < times; i++)
            {
                _desktop.View.Draw(Transaction, 1.0f);
            }
        }

        public void Pan(Vector2 pan)
        {
            _view.ViewportTransform.Pan = pan;
            _view.SynchronizeDocument();
            _desktop.Update();
            Draw(1);
        }
    }
}
