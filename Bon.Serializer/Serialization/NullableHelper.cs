using System.Runtime.CompilerServices;

namespace Bon.Serializer.Serialization;

/// <summary>
/// Gets and sets the two parts of a nullable value without a branch. The JIT compiler turns a conditional expression into a branch, which is
/// slow if the processor cannot predict which values are null.
/// </summary>
internal static class NullableHelper
{
    /// <summary>
    /// Returns a number in which all bits are set if the value is null, and otherwise no bits.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static ulong GetNullMask<T>(T? value) where T : struct
    {
        var hasValue = value.HasValue;
        return Unsafe.As<bool, byte>(ref hasValue) - 1UL;
    }

    /// <summary>
    /// Sets the element to null if <paramref name="hasValue"/> is false. The value should then be zero.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static void Set<T>(ref T? element, bool hasValue, T value) where T : struct
    {
        // A Nullable<T> always starts with the field for HasValue. The runtime itself depends on this.
        Unsafe.As<T?, bool>(ref element) = hasValue;
        Unsafe.AsRef(in Nullable.GetValueRefOrDefaultRef(ref element)) = value;
    }
}
