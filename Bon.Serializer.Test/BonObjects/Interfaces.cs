namespace Bon.Serializer.Test.BonObjects;

[BonObject]
[BonDerivedType(BonSerializerTestBase.DogId, typeof(Dog))]
[BonDerivedType(BonSerializerTestBase.CatId, typeof(Cat))]
public interface IAnimal;

[BonObject]
[BonDerivedType(BonSerializerTestBase.DogId, typeof(Dog))]
public interface IDog : IAnimal;

[BonObject]
[BonDerivedType(BonSerializerTestBase.CatId, typeof(Cat))]
public interface ICat : IAnimal;

[BonObject]
[BonDerivedType(BonSerializerTestBase.DogId, typeof(WithInt))]
[BonDerivedType(BonSerializerTestBase.CatId, typeof(WithString))]
public interface IAnimalImitation;

[BonObject]
[BonDerivedType(BonSerializerTestBase.DogId, typeof(WithNullableInt))]
[BonDerivedType(BonSerializerTestBase.CatId, typeof(WithString))]
public interface IAnimalFailedImitation;
