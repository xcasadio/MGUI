using MGUI.Core.UI;
using MGUI.Core.UI.Brushes.BorderBrushes;
using MGUI.Core.UI.Brushes.FillBrushes;
using MGUI.Core.UI.Graph;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace MGUI.Tests.Graph;

public class GraphHostHooksTests
{
    private sealed class AnyNumberRule : GraphTypeCompatibilityService
    {
        public override bool AreTypesCompatible(GraphDocument document, GraphPortModel sourcePort, GraphPortModel targetPort)
            => sourcePort.ValueType == GraphValueType.Float || base.AreTypesCompatible(document, sourcePort, targetPort);
    }

    private sealed class CountingHistory : GraphCommandStack
    {
        public List<string> Executed { get; } = new();
        public int Undone { get; private set; }

        public override bool Execute(GraphDocument document, IGraphCommand command)
        {
            if (!base.Execute(document, command))
            {
                return false;
            }

            Executed.Add(command.Name);
            return true;
        }

        public override bool Undo(GraphDocument document)
        {
            Undone++;
            return base.Undo(document);
        }
    }

    [Fact]
    public void AHostRule_DecidesConnections_TheDragAndThePaletteAlike()
    {
        MGGraphView view = CreateGraphView();
        (GraphPortModel number, GraphPortModel color) = AddPorts(view.Document, GraphValueType.Float, GraphValueType.Color);
        GraphNodeDefinition takesColor = new("mix", "Mix", "Math", new[]
        {
            new GraphPortDefinition("In", GraphPortDirection.Input, GraphValueType.Color),
        });
        view.NodePalette = new GraphNodePalette(new[] { takesColor });

        Assert.False(view.ConnectionController.TryCreateConnection(number.Id, color.Id));
        Assert.Empty(view.NodePalette.GetDefinitions(number, view.Document));

        view.Document.Compatibility = new AnyNumberRule();

        Assert.Single(view.NodePalette.GetDefinitions(number, view.Document));
        Assert.True(view.ConnectionController.TryCreateConnection(number.Id, color.Id));
        Assert.True(new GraphDocumentValidator().Validate(view.Document).IsValid);
        int entries = view.Commands.UndoCount;
        Assert.NotNull(view.CreateNodeFromDefinition(takesColor, new Vector2(300, 300), number.Id));
        Assert.Equal(2, view.Document.Edges.Count);

        // The node and its wire are one gesture.
        Assert.Equal(entries + 1, view.Commands.UndoCount);
        int nodes = view.Document.Nodes.Count;
        Assert.True(view.Commands.Undo(view.Document));
        Assert.Single(view.Document.Edges);
        Assert.Equal(nodes - 1, view.Document.Nodes.Count);
        Assert.True(view.Commands.Redo(view.Document));
        Assert.Equal(2, view.Document.Edges.Count);
    }

    [Fact]
    public void ANodeMarkedInError_DrawsTheErrorBorder_SelectedOrNot_UntilTheMarkIsRemoved()
    {
        MGGraphView view = CreateGraphView();
        GraphNodeModel model = view.Document.AddNode(Guid.NewGuid(), "Value", "Value", Vector2.Zero);
        view.SynchronizeDocument();
        Assert.True(view.TryGetNodeControl(model.Id, out MGGraphNode node));
        var plain = node.OuterBorder.BorderThickness;

        model.EditorMetadata["HasError"] = "true";
        view.Document.NotifyGraphChanged();

        Color Drawn() => ((MGSolidFillBrush)((MGUniformBorderBrush)node.OuterBorder.BorderBrush).Brush).Color;
        Color error = new(225, 75, 65);
        Assert.Equal(error, Drawn());
        Assert.NotEqual(plain, node.OuterBorder.BorderThickness);
        view.SelectNode(model.Id);
        Assert.Equal(error, Drawn());

        model.EditorMetadata.Remove("HasError");
        view.Document.NotifyGraphChanged();

        Assert.NotEqual(error, Drawn());
    }

    [Fact]
    public void AHostHistory_ReceivesEveryGestureAndTheShortcut()
    {
        MGGraphView view = CreateGraphView();
        CountingHistory history = new();
        view.Commands = history;
        Guid nodeId = view.Document.AddNode(Guid.NewGuid(), "Value", "Value", Vector2.Zero).Id;
        view.SelectNode(nodeId);

        Assert.True(view.MoveSelectedNodesBy(new Vector2(20, 0)));
        Assert.True(view.DeleteSelection());
        Assert.True(view.HandleGraphShortcut(Keys.Z, controlDown: true));

        Assert.Equal(2, history.Executed.Count);
        Assert.Equal(1, history.Undone);
        Assert.NotNull(view.Document.TryGetNode(nodeId));

        view.Commands = null;
        Assert.IsType<GraphCommandStack>(view.Commands);
    }

    [Fact]
    public void ASingleInputThatHasAWire_RefusesAnother_UnlessTheViewReplacesIt()
    {
        MGGraphView view = CreateGraphView();
        (GraphPortModel first, GraphPortModel input) = AddPorts(view.Document, GraphValueType.Float, GraphValueType.Float);
        (GraphPortModel second, _) = AddPorts(view.Document, GraphValueType.Float, GraphValueType.Float);
        Assert.True(view.ConnectionController.TryCreateConnection(first.Id, input.Id));

        Assert.False(view.ConnectionController.TryCreateConnection(second.Id, input.Id));

        view.ReplaceSingleInputConnections = true;
        Assert.True(view.ConnectionController.Validate(second.Id, input.Id).IsValid);
        Assert.False(view.ConnectionController.TryCreateConnection(first.Id, input.Id));
        int undoCount = view.Commands.UndoCount;
        Assert.True(view.ConnectionController.TryCreateConnection(second.Id, input.Id));

        Assert.Equal(second.Id, Assert.Single(view.Document.Edges).SourcePortId);
        Assert.Equal(undoCount + 1, view.Commands.UndoCount);
        Assert.True(view.Commands.Undo(view.Document));
        Assert.Equal(first.Id, Assert.Single(view.Document.Edges).SourcePortId);
        Assert.True(view.Commands.Redo(view.Document));
        Assert.Equal(second.Id, Assert.Single(view.Document.Edges).SourcePortId);
    }

    [Fact]
    public void SettingANodeProperty_IsOneUndoableStep()
    {
        MGGraphView view = CreateGraphView();
        GraphNodeModel node = view.Document.AddNode(Guid.NewGuid(), "Value", "Value", Vector2.Zero);
        int changes = 0;
        view.Document.GraphChanged += (_, _) => changes++;

        Assert.True(view.Commands.Execute(view.Document, new SetNodePropertyCommand(node.Id, "value", "1")));
        Assert.True(view.Commands.Execute(view.Document, new SetNodePropertyCommand(node.Id, "value", "2")));
        Assert.False(view.Commands.Execute(view.Document, new SetNodePropertyCommand(node.Id, "value", "2")));

        Assert.Equal(2, changes);
        Assert.True(view.Commands.Undo(view.Document));
        Assert.Equal("1", node.Properties["value"]);
        Assert.True(view.Commands.Undo(view.Document));
        Assert.False(node.Properties.ContainsKey("value"));
        Assert.True(view.Commands.Redo(view.Document));
        Assert.Equal("1", node.Properties["value"]);
    }

    [Fact]
    public void APermanentNode_IsNeitherDeletedNorCopied()
    {
        MGGraphView view = CreateGraphView();
        GraphNodeModel result = view.Document.AddNode(Guid.NewGuid(), "Result", "Result", Vector2.Zero);
        result.EditorMetadata[MGGraphView.PermanentNodeMetadataKey] = "true";
        GraphNodeModel other = view.Document.AddNode(Guid.NewGuid(), "Value", "Value", new Vector2(200, 0));
        string clipboard = string.Empty;
        view.ClipboardTextWriter = text => clipboard = text;
        view.ClipboardTextReader = () => clipboard;
        view.SelectNode(result.Id);
        view.SelectNode(other.Id, additive: true);

        Assert.True(view.CopySelectionToClipboard());
        Assert.True(view.PasteFromClipboard(new Vector2(400, 0)));
        Assert.Equal(3, view.Document.Nodes.Count);
        Assert.Single(view.Document.Nodes, node => node.NodeType == "Result");

        view.SelectNode(result.Id);
        Assert.False(view.DeleteSelection());
        view.SelectNode(other.Id, additive: true);
        Assert.True(view.DeleteSelection());
        Assert.NotNull(view.Document.TryGetNode(result.Id));
        Assert.Null(view.Document.TryGetNode(other.Id));
    }

    private static (GraphPortModel Output, GraphPortModel Input) AddPorts(GraphDocument document, GraphValueType output, GraphValueType input)
    {
        Guid source = document.AddNode(Guid.NewGuid(), "Value", "Source", Vector2.Zero).Id;
        Guid target = document.AddNode(Guid.NewGuid(), "Value", "Target", new Vector2(200, 0)).Id;
        return (document.AddPort(source, Guid.NewGuid(), "Out", GraphPortDirection.Output, output, GraphPortCardinality.Multiple),
            document.AddPort(target, Guid.NewGuid(), "In", GraphPortDirection.Input, input));
    }

    private static MGGraphView CreateGraphView()
    {
        GraphTestRuntime runtime = new(new Rectangle(0, 0, 800, 600));
        MGDesktop desktop = new(runtime);
        MGWindow window = new(desktop, 0, 0, 640, 360)
        {
            WindowStyle = WindowStyle.None,
        };
        return new MGGraphView(window);
    }
}
