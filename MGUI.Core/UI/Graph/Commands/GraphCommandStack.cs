namespace MGUI.Core.UI.Graph;

/// <summary>
/// The undo history of a <see cref="MGGraphView"/>. A host with its own history derives from it, overrides the members
/// and gives it to <see cref="MGGraphView.Commands"/>.
/// </summary>
public class GraphCommandStack
{
    private readonly List<IGraphCommand> UndoStack = new();
    private readonly List<IGraphCommand> RedoStack = new();

    public int Capacity { get; }
    public virtual bool CanUndo => UndoStack.Count > 0;
    public virtual bool CanRedo => RedoStack.Count > 0;
    public virtual int UndoCount => UndoStack.Count;
    public virtual int RedoCount => RedoStack.Count;

    public GraphCommandStack(int capacity = 100)
    {
        Capacity = Math.Max(1, capacity);
    }

    public virtual bool Execute(GraphDocument document, IGraphCommand command)
    {
        if (document == null || command == null || !command.Execute(document))
        {
            return false;
        }

        UndoStack.Add(command);
        if (UndoStack.Count > Capacity)
        {
            UndoStack.RemoveAt(0);
        }

        RedoStack.Clear();
        return true;
    }

    public virtual bool Undo(GraphDocument document)
    {
        if (document == null || UndoStack.Count == 0)
        {
            return false;
        }

        var index = UndoStack.Count - 1;
        var command = UndoStack[index];
        UndoStack.RemoveAt(index);
        if (!command.Undo(document))
        {
            return false;
        }

        RedoStack.Add(command);
        return true;
    }

    public virtual bool Redo(GraphDocument document)
    {
        if (document == null || RedoStack.Count == 0)
        {
            return false;
        }

        var index = RedoStack.Count - 1;
        var command = RedoStack[index];
        RedoStack.RemoveAt(index);
        if (!command.Execute(document))
        {
            return false;
        }

        UndoStack.Add(command);
        return true;
    }

    public virtual void Clear()
    {
        UndoStack.Clear();
        RedoStack.Clear();
    }
}