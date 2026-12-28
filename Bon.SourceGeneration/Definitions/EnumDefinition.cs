namespace Bon.SourceGeneration.Definitions
{
    internal sealed class EnumDefinition : Definition, IGeneratedOnlyDefinition
    {
        /// <summary>
        /// Has the same nullability as the enum definition.
        /// </summary>
        public NativeDefinition UnderlyingDefinition { get; }

        public EnumDefinition(string type, NativeDefinition underlyingDefinition) :
            base(type, underlyingDefinition.SchemaType, true, underlyingDefinition.IsNullable)
        {
            UnderlyingDefinition = underlyingDefinition;
        }

        // The schema type is not sufficient, because all nullable signed types have the same schema type, and so do the unsigned types.
        public override bool Equals(object obj, AncestorCollection ancestors) =>
            obj is EnumDefinition other &&
            UnderlyingDefinition.Equals(other.UnderlyingDefinition) &&
            base.Equals(obj, ancestors);

        public IGeneratedOnlyDefinition SwapNullability() =>
            new EnumDefinition(Helper.SwapNullability(Type, IsValueType), UnderlyingDefinition.SwapNullability());
    }
}
