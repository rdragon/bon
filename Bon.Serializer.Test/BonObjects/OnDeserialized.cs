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
