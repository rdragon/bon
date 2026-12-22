namespace Bon.Serializer.Test.BonObjects;

[BonObject]
public sealed class ClassWithOnDeserialized
{
    [BonMember(1)] public int Int1 { get; set; }
    [BonMember(2)] public int Int2 { get; set; }
    [BonIgnore] public int OnDeserializedCalls { get; set; }

    public void OnDeserialized() => OnDeserializedCalls++;
}

[BonObject]
public struct StructWithOnDeserialized
{
    [BonMember(1)] public int Int1 { get; set; }
    [BonMember(2)] public int Int2 { get; set; }
    [BonIgnore] public int OnDeserializedCalls { get; set; }

    public void OnDeserialized() => OnDeserializedCalls++;
}

public abstract class OnDeserializedBase
{
    [BonMember(1)] public int Int1 { get; set; }
    [BonIgnore] public int OnDeserializedCalls { get; set; }

    public virtual void OnDeserialized() => OnDeserializedCalls++;
}

[BonObject]
public sealed class ClassWithInheritedOnDeserialized : OnDeserializedBase
{
    [BonMember(2)] public int Int2 { get; set; }
}

[BonObject]
public sealed class ClassWithOverriddenOnDeserialized : OnDeserializedBase
{
    [BonMember(2)] public int Int2 { get; set; }

    public override void OnDeserialized() => OnDeserializedCalls += 10;
}
