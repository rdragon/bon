using Bon.SourceGeneration.Definitions;

namespace Bon.SourceGeneration
{
    /// <summary>
    /// Represents a property or field of a custom class or struct.
    /// </summary>
    internal sealed class Member : IMember
    {
        /// <summary>
        /// The ID of the virtual member. It is reserved for this, so that the data of a virtual member is never read into a
        /// member of the user.
        /// </summary>
        public const int VirtualId = int.MaxValue;

        /// <summary>
        /// The name of the member, e.g. "ExampleProperty".
        /// </summary>
        public string Name { get; }

        /// <summary>
        /// The name of the member as it should be written in code. Only differs from <see cref="Name"/> for keywords, e.g. "@class".
        /// </summary>
        public string Identifier => Name.EscapeKeyword();

        /// <summary>
        /// The ID of this member as defined in the BonMember attribute.
        /// </summary>
        public int Id { get; }

        public IDefinition Definition { get; }

        public bool HasSetter { get; }

        /// <summary>
        /// Whether the member has the required keyword and the constructor is not marked with SetsRequiredMembers.
        /// The compiler only accepts a call to this constructor if an object initializer sets the member.
        /// </summary>
        public bool RequiresInitializer { get; set; }

        /// <summary>
        /// The index of the argument corresponding to this member in the constructor.
        /// E.g. if this member corresponds to the first argument in the constructor of the class or struct then this value is 0.
        /// </summary>
        public int ConstructorIndex { get; set; }

        /// <summary>
        /// The default value of the constructor parameter that corresponds to this member, written as code.
        /// Null if there is no such default value, or if it has no literal, which includes the value null.
        /// The default value of the type is then used.
        /// </summary>
        public string DefaultArgument { get; set; }

        /// <summary>
        /// Sets the property after the instance has been created. Null if the member can be assigned directly, which is the
        /// case for fields and for properties without the init modifier.
        /// </summary>
        public Accessor InitAccessor { get; set; }

        /// <summary>
        /// A virtual member is a member that does not exist on the type.
        /// A virtual member is added to empty records so that the serialization of any record contains at least one byte.
        /// This prevents small messages to be deserialized to enormous objects.
        /// </summary>
        public bool IsVirtual { get; private set; }

        public Member(string name, int id, IDefinition definition, bool hasSetter)
        {
            Name = name;
            Id = id;
            Definition = definition;
            HasSetter = hasSetter;
        }

        public bool Equals(object obj, AncestorCollection ancestors)
        {
            return
                obj is Member member &&
                member.Name == Name &&
                member.Id == Id &&
                member.ConstructorIndex == ConstructorIndex &&
                member.HasSetter == HasSetter &&
                member.RequiresInitializer == RequiresInitializer &&
                member.DefaultArgument == DefaultArgument &&
                Equals(member.InitAccessor, InitAccessor) &&
                member.Definition.Equals(Definition, ancestors);
        }

        public void AppendHashCode(AncestorCollection ancestors, ref int hashCode)
        {
            hashCode = hashCode.AddHashOf(Name)
                .AddHashOf(Id)
                .AddHashOf(ConstructorIndex)
                .AddHashOf(HasSetter)
                .AddHashOf(RequiresInitializer)
                .AddHashOf(DefaultArgument);

            Definition.AppendHashCode(ancestors, ref hashCode);
        }

        public override string ToString() => Name;

        public static Member CreateVirtualMember()
        {
            return new Member("_", VirtualId, NativeDefinition.GetNativeDefinition("string"), false) { IsVirtual = true };
        }
    }
}
