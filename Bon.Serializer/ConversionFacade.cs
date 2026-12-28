namespace Bon.Serializer;

/// <summary>
/// This class is being called by the source generation context, see <see cref="ISourceGenerationContext.AddConversions"/>.
/// It contains what is needed to read a record or union that was written with another schema than its type currently has.
/// </summary>
public sealed class ConversionFacade
{
    internal ConversionFacade()
    {
    }

    /// <summary>
    /// Contains for each member of each record and union the type of the member.
    /// For each <see cref="BonDerivedTypeAttribute"/> and <see cref="BonMemberAttribute"/> there is one entry in this dictionary.
    /// </summary>
    internal Dictionary<(Type Type, int MemberId), Type> MemberTypes { get; } = [];

    /// <summary>
    /// Contains for each record a factory method that creates a deserializer for that record.
    /// 
    /// The deserializer method accepts an array of functions.
    /// Half of the functions are skippers. These skip members of the source schema that are not present in the target schema,
    /// or that have a type that cannot be converted to the type of the target member.
    /// 
    /// The other half are reader factories. For every member of the target schema there is one reader factory.
    /// It produces a reader that reads the member from the input stream and transforms it to the target type.
    /// The factory is null when the source schema does not contain a member that corresponds to the target schema member,
    /// or when the type of that member cannot be converted.
    /// The member is then not set.
    /// 
    /// The reason for using factories instead of readers directly is that schemas can be recursive.
    /// </summary>
    internal Dictionary<Type, Delegate> ReaderFactories { get; } = [];

    public void AddMemberType(Type declaringType, int memberId, Type memberType) => MemberTypes[(declaringType, memberId)] = memberType;

    public void AddReaderFactory(Type type, Delegate factory) => ReaderFactories[type] = factory;
}
