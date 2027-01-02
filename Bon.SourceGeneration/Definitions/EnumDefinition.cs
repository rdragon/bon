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

        public IGeneratedOnlyDefinition SwapNullability() =>
            new EnumDefinition(Helper.SwapNullability(Type, IsValueType), UnderlyingDefinition.SwapNullability());
    }
}
