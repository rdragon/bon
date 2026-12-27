using Bon.SourceGeneration.Definitions;
using System.Collections.Generic;
using System.Linq;

namespace Bon.SourceGeneration.CodeGenerators
{
    /// <summary>
    /// Generates for each enum a call that makes it possible to read the enum, and its nullable form, from data with another type.
    /// </summary>
    internal sealed class EnumDataGenerator
    {
        private readonly CodeGenerator _codeGenerator;

        public EnumDataGenerator(CodeGenerator codeGenerator)
        {
            _codeGenerator = codeGenerator;
        }

        public void Run(IEnumerable<EnumDefinition> enumDefinitions)
        {
            _codeGenerator.StartNewSection();

            // AddEnum also handles the nullable form.
            foreach (var definition in enumDefinitions.Where(x => !x.IsNullable))
            {
                AddEnumData(definition);
            }
        }

        private void AddEnumData(EnumDefinition definition)
        {
            var type = definition.Type;
            var underlyingType = definition.UnderlyingDefinition.Type;

            _codeGenerator.AddStatement($"bonFacade.AddEnum<{type}, {underlyingType}>(x => ({type})x);");
        }
    }
}
