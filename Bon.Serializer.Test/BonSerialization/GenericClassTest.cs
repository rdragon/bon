namespace Bon.Serializer.Test.BonSerialization;

public sealed class GenericClassTest : BonSerializerTestBase
{
    [Fact]
    public void AnnotatedMembers()
    {
        var value = new WithAnnotatedMembers(
            new(1), new(2), new("a"), new((3, "b")), new(DayOfWeek.Friday), new(new House(4)), new(5));

        Assert.Equal(value, Serialize(value).DeserializeFast<WithAnnotatedMembers>());
    }

    [Fact]
    public void AnnotatedMembersWithDefaultValues()
    {
        var value = new WithAnnotatedMembers(
            new(0), new(null), new(null), new(default), new(default(DayOfWeek)), new(default(House)), new(null));

        Assert.Equal(value, Serialize(value).DeserializeFast<WithAnnotatedMembers>());
    }

    /// <summary>
    /// No type refers to this closed generic type. It is only listed in a BonIncludeType attribute on the context.
    /// </summary>
    [Fact]
    public void TypeInBonIncludeTypeAttribute()
    {
        var value = new WithAnnotatedMember<Guid>(Guid.NewGuid());

        Assert.Equal(value, Serialize(value).DeserializeFast<WithAnnotatedMember<Guid>>());
    }

    // The type argument determines whether the member is nullable, not the question mark.
    [Fact] public void AnnotatedIntIsNotNullable() => Assert.Equal(typeof(int), GetValueSchemaType<int>());
    [Fact] public void AnnotatedNullableIntIsNullable() => Assert.Equal(typeof(int?), GetValueSchemaType<int?>());

    private Type GetValueSchemaType<T>()
    {
        var memberSchema = BonSerializer.GetSchema(typeof(WithAnnotatedMember<T>)).Members[0].Schema;

        return memberSchema == BonSerializer.GetSchema(typeof(int)) ? typeof(int) :
            memberSchema == BonSerializer.GetSchema(typeof(int?)) ? typeof(int?) :
            throw new InvalidOperationException();
    }
}
