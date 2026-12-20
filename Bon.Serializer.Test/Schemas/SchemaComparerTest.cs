namespace Bon.Serializer.Test.Schemas;

public sealed class SchemaComparerTest
{
    private static Schema Array(Schema element) => Schema.Create(SchemaType.Array, [element]);
    private static Schema Tuple2(Schema first, Schema second) => Schema.Create(SchemaType.Tuple2, [first, second]);
    private static Schema NullableTuple2(Schema first, Schema second) => Schema.Create(SchemaType.NullableTuple2, [first, second]);
    private static Schema Tuple3(Schema first, Schema second, Schema third) => Schema.Create(SchemaType.Tuple3, [first, second, third]);

    private static Schema Record(int layoutId, params SchemaMember[] members) =>
        Schema.Create(SchemaType.Record, null, layoutId, members);

    private static void RequireEqual(Schema left, Schema right)
    {
        Assert.True(SchemaComparer.Equals(left, right));
        Assert.True(SchemaComparer.Equals(right, left));
        Assert.Equal(SchemaComparer.GetHashCode(left), SchemaComparer.GetHashCode(right));

        Assert.True(left.Equals(right));
        Assert.Equal(left.GetHashCode(), right.GetHashCode());
    }

    private static void RequireDifferent(Schema left, Schema right)
    {
        Assert.False(SchemaComparer.Equals(left, right));
        Assert.False(SchemaComparer.Equals(right, left));
        Assert.False(left.Equals(right));
    }

    // Arrays

    [Fact] public void SameArraysAreEqual() => RequireEqual(Array(Schema.Int), Array(Schema.Int));
    [Fact] public void ArrayIsEqualToItself() => RequireEqual(Array(Schema.Int), Array(Schema.Int).GetClone(SchemaType.Array));
    [Fact] public void ArraysOfDifferentElementsAreDifferent() => RequireDifferent(Array(Schema.Int), Array(Schema.Long));
    [Fact] public void ArrayOfNullableElementsIsDifferent() => RequireDifferent(Array(Schema.Int), Array(Schema.WholeNumber));

    [Fact]
    public void NestedArraysAreEqual() => RequireEqual(Array(Array(Schema.String)), Array(Array(Schema.String)));

    [Fact]
    public void NestedArraysWithDifferentInnerElementsAreDifferent() =>
        RequireDifferent(Array(Array(Schema.String)), Array(Array(Schema.Int)));

    [Fact]
    public void ArrayAndNestedArrayAreDifferent() => RequireDifferent(Array(Schema.Int), Array(Array(Schema.Int)));

    [Fact]
    public void ArraysWithDifferentNumbersOfSchemaArgumentsAreDifferent() =>
        RequireDifferent(Array(Schema.Int), Schema.Create(SchemaType.Array, [Schema.Int, Schema.Int]));

    [Fact]
    public void ArraysWithoutSchemaArgumentsAreEqual() =>
        RequireEqual(Schema.Create(SchemaType.Array), Schema.Create(SchemaType.Array));

    [Fact]
    public void ArrayWithoutSchemaArgumentsIsDifferentFromArrayWithOne() =>
        RequireDifferent(Schema.Create(SchemaType.Array), Array(Schema.Int));

    [Fact]
    public void ByteArrayIsAnArrayOfBytes() => RequireEqual(Schema.ByteArray, Array(Schema.Byte));

    // Tuples

    [Fact] public void SameTuple2sAreEqual() => RequireEqual(Tuple2(Schema.Int, Schema.String), Tuple2(Schema.Int, Schema.String));
    [Fact] public void Tuple2sWithDifferentFirstItemsAreDifferent() => RequireDifferent(Tuple2(Schema.Int, Schema.String), Tuple2(Schema.Long, Schema.String));
    [Fact] public void Tuple2sWithDifferentSecondItemsAreDifferent() => RequireDifferent(Tuple2(Schema.Int, Schema.String), Tuple2(Schema.Int, Schema.Long));
    [Fact] public void Tuple2sWithSwappedItemsAreDifferent() => RequireDifferent(Tuple2(Schema.Int, Schema.String), Tuple2(Schema.String, Schema.Int));
    [Fact] public void Tuple2AndNullableTuple2AreDifferent() => RequireDifferent(Tuple2(Schema.Int, Schema.String), NullableTuple2(Schema.Int, Schema.String));
    [Fact] public void NullableTuple2sAreEqual() => RequireEqual(NullableTuple2(Schema.Int, Schema.String), NullableTuple2(Schema.Int, Schema.String));

    [Fact]
    public void SameTuple3sAreEqual() =>
        RequireEqual(Tuple3(Schema.Int, Schema.String, Schema.Long), Tuple3(Schema.Int, Schema.String, Schema.Long));

    [Fact]
    public void Tuple3sWithDifferentThirdItemsAreDifferent() =>
        RequireDifferent(Tuple3(Schema.Int, Schema.String, Schema.Long), Tuple3(Schema.Int, Schema.String, Schema.Short));

    [Fact]
    public void Tuple3AndNullableTuple3AreDifferent() =>
        RequireDifferent(
            Tuple3(Schema.Int, Schema.String, Schema.Long),
            Schema.Create(SchemaType.NullableTuple3, [Schema.Int, Schema.String, Schema.Long]));

    [Fact]
    public void Tuple2AndTuple3AreDifferent() =>
        RequireDifferent(Tuple2(Schema.Int, Schema.String), Tuple3(Schema.Int, Schema.String, Schema.Long));

    [Fact]
    public void TuplesWithDifferentNumbersOfSchemaArgumentsAreDifferent() =>
        RequireDifferent(Tuple2(Schema.Int, Schema.String), Schema.Create(SchemaType.Tuple2, [Schema.Int]));

    [Fact]
    public void ArrayOfTuplesAreEqual() =>
        RequireEqual(Array(Tuple2(Schema.Int, Schema.String)), Array(Tuple2(Schema.Int, Schema.String)));

    [Fact]
    public void ArrayOfTuplesWithDifferentItemsAreDifferent() =>
        RequireDifferent(Array(Tuple2(Schema.Int, Schema.String)), Array(Tuple2(Schema.Int, Schema.Long)));

    [Fact]
    public void ArrayOfTuplesAndTupleOfArraysAreDifferent() =>
        RequireDifferent(Array(Tuple2(Schema.Int, Schema.Int)), Tuple2(Array(Schema.Int), Array(Schema.Int)));

    [Fact]
    public void TuplesOfArraysAreEqual() =>
        RequireEqual(Tuple2(Array(Schema.Int), Schema.String), Tuple2(Array(Schema.Int), Schema.String));

    // Native schemas

    [Fact] public void NativeSchemasOfTheSameTypeAreEqual() => RequireEqual(Schema.Int, Schema.Int);
    [Fact] public void NativeSchemasOfDifferentTypesAreDifferent() => RequireDifferent(Schema.Int, Schema.UInt);

    [Fact]
    public void NativeSchemasAreComparedByTypeOnly() =>
        RequireEqual(Schema.Int, Schema.Create(SchemaType.Int, forceNewSchema: true));

    // Custom schemas: only the layout ID counts.

    [Fact] public void RecordsWithTheSameLayoutIdAreEqual() => RequireEqual(Record(3), Record(3));
    [Fact] public void RecordsWithDifferentLayoutIdsAreDifferent() => RequireDifferent(Record(3), Record(4));

    [Fact]
    public void MembersOfCustomSchemasAreNotCompared() =>
        RequireEqual(Record(3, new SchemaMember(1, Schema.Int)), Record(3, new SchemaMember(2, Schema.String)));

    [Fact]
    public void RecordAndNullableRecordAreDifferent() =>
        RequireDifferent(Record(3), Schema.Create(SchemaType.NullableRecord, null, 3));

    [Fact]
    public void RecordAndUnionAreDifferent() => RequireDifferent(Record(3), Schema.Create(SchemaType.Union, null, 3));

    [Fact]
    public void UnionsWithTheSameLayoutIdAreEqual() =>
        RequireEqual(Schema.Create(SchemaType.Union, null, 8), Schema.Create(SchemaType.Union, null, 8));

    [Fact]
    public void ArraysOfRecordsAreComparedByLayoutId()
    {
        RequireEqual(Array(Record(3)), Array(Record(3, new SchemaMember(1, Schema.Int))));
        RequireDifferent(Array(Record(3)), Array(Record(4)));
    }

    [Fact]
    public void TuplesOfRecordsAreComparedByLayoutId()
    {
        RequireEqual(Tuple2(Record(3), Schema.Int), Tuple2(Record(3), Schema.Int));
        RequireDifferent(Tuple2(Record(3), Schema.Int), Tuple2(Record(4), Schema.Int));
    }

    [Fact]
    public void RecursiveSchemasCanBeCompared()
    {
        var left = Schema.Create(SchemaType.NullableRecord, null, 1);
        left.Members = [new SchemaMember(1, left)];
        var right = Schema.Create(SchemaType.NullableRecord, null, 1);
        right.Members = [new SchemaMember(1, right)];

        RequireEqual(left, right);
    }

    // Hashing and equality of schemas in general

    [Fact]
    public void HashCodeDependsOnTheOrderOfSchemaArguments() =>
        Assert.NotEqual(
            SchemaComparer.GetHashCode(Tuple2(Schema.Int, Schema.String)),
            SchemaComparer.GetHashCode(Tuple2(Schema.String, Schema.Int)));

    [Fact]
    public void SchemasCanBeUsedAsDictionaryKeys()
    {
        var dictionary = new Dictionary<Schema, string>
        {
            [Array(Tuple2(Schema.Int, Schema.String))] = "array of tuples",
            [Tuple3(Schema.Int, Schema.String, Schema.Long)] = "tuple3",
            [Record(5)] = "record",
        };

        Assert.Equal("array of tuples", dictionary[Array(Tuple2(Schema.Int, Schema.String))]);
        Assert.Equal("tuple3", dictionary[Tuple3(Schema.Int, Schema.String, Schema.Long)]);
        Assert.Equal("record", dictionary[Record(5, new SchemaMember(1, Schema.Int))]);
        Assert.False(dictionary.ContainsKey(Array(Tuple2(Schema.Int, Schema.Long))));
    }

    [Fact]
    public void SchemaIsNotEqualToOtherObjects()
    {
        Assert.False(Schema.Int.Equals(null));
        Assert.False(Schema.Int.Equals("Int"));
        Assert.False(Schema.Int.Equals(SchemaType.Int));
    }
}
