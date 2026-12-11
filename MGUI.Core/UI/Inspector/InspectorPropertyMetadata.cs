namespace MGUI.Core.UI.Inspector;

/// <summary>Display hints of an <see cref="IInspectorProperty"/>. Immutable; <see cref="None"/> is shared.</summary>
public sealed class InspectorPropertyMetadata
{
    public static readonly InspectorPropertyMetadata None = new();

    /// <summary>Lowest accepted value of a numeric property, or null.</summary>
    public double? Minimum { get; init; }

    /// <summary>Highest accepted value of a numeric property, or null.</summary>
    public double? Maximum { get; init; }

    /// <summary>Increment of a numeric property, or null for the editor default.</summary>
    public double? Step { get; init; }

    /// <summary>True when a string property is edited on several lines.</summary>
    public bool IsMultiline { get; init; }

    /// <summary>True when both <see cref="Minimum"/> and <see cref="Maximum"/> are set: the value can be shown as a slider.</summary>
    public bool HasRange => Minimum.HasValue && Maximum.HasValue;

    /// <summary>Throws when <see cref="Minimum"/> is greater than <see cref="Maximum"/> or <see cref="Step"/> is not positive.</summary>
    public InspectorPropertyMetadata Validate()
    {
        if (Minimum.HasValue && Maximum.HasValue && Minimum.Value > Maximum.Value)
        {
            throw new ArgumentException($"{nameof(Minimum)} ({Minimum.Value}) is greater than {nameof(Maximum)} ({Maximum.Value}).");
        }

        if (Step.HasValue && !(Step.Value > 0))
        {
            throw new ArgumentException($"{nameof(Step)} ({Step.Value}) must be positive.");
        }

        return this;
    }
}
