namespace Bon.Serializer.Test.BonObjects;

[BonSerializerContext]
[BonIncludeType(typeof(WithAnnotatedMember<Guid>))]
public partial class TestBonSerializerContext : IBonSerializerContext
{
}
