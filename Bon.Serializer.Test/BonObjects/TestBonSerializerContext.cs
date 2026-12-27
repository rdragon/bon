namespace Bon.Serializer.Test.BonObjects;

[BonSerializerContext]
[BonIncludeType(typeof(WithAnnotatedMember<Guid>))]
[BonIncludeType(typeof(Bon.Serializer.Test.BonSerialization.Conversions.Constrained<int, string>))]
[BonIncludeType(typeof(Bon.Serializer.Test.BonSerialization.Conversions.Outer<int>.Inner<string>))]
[BonIncludeType(typeof(Bon.Serializer.Test.BonSerialization.Conversions.Shadowing<int>.Inner<string>))]
public partial class TestBonSerializerContext : IBonSerializerContext
{
}
