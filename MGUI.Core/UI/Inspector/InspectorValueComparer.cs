using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace MGUI.Core.UI.Inspector;

/// <summary>Tells whether a value changed since it was shown, without boxing. <see cref="EqualityComparer{T}.Default"/> boxes both values
/// of a struct that does not implement <see cref="IEquatable{T}"/>; for such a struct without references this comparer compares the bytes
/// instead (two values that are equal but differ in bits, such as 0 and -0, only cause the value to be shown again). A struct holding
/// references and not implementing <see cref="IEquatable{T}"/> still goes through the default comparer.</summary>
public sealed class InspectorValueComparer<T> : IEqualityComparer<T>
{
    public static readonly IEqualityComparer<T> Instance = Create();

    private InspectorValueComparer()
    {
    }

    private static IEqualityComparer<T> Create()
    {
        var type = typeof(T);
        if (!type.IsValueType || typeof(IEquatable<T>).IsAssignableFrom(type) || RuntimeHelpers.IsReferenceOrContainsReferences<T>())
        {
            return EqualityComparer<T>.Default;
        }

        return new InspectorValueComparer<T>();
    }

    public bool Equals(T x, T y)
    {
        var size = Unsafe.SizeOf<T>();
        var left = MemoryMarshal.CreateReadOnlySpan(ref Unsafe.As<T, byte>(ref x), size);
        var right = MemoryMarshal.CreateReadOnlySpan(ref Unsafe.As<T, byte>(ref y), size);
        return left.SequenceEqual(right);
    }

    public int GetHashCode(T obj)
    {
        var size = Unsafe.SizeOf<T>();
        HashCode hash = new();
        hash.AddBytes(MemoryMarshal.CreateReadOnlySpan(ref Unsafe.As<T, byte>(ref obj), size));
        return hash.ToHashCode();
    }
}
