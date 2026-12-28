namespace Bon.Serializer;

/// <param name="ItemTypes">Contains two or three types.</param>
internal sealed record class TupleType(Type[] ItemTypes, bool IsNullable);

/// <summary>
/// Wraps the type of a class to denote the non-nullable version of the type.
/// This is needed because non-nullable reference types are not supported during runtime.
/// </summary>
public readonly record struct NotNull<T>(T Value);
