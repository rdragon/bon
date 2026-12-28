using Bon.SourceGeneration.Definitions;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Bon.SourceGeneration.CodeGenerators
{
    /// <summary>
    /// Generates for each and every definition it can find a schema (except the native definitions).
    /// It then publishes the schemas of all found <see cref="IGeneratedOnlyDefinition"/>s.
    /// </summary>
    internal sealed class SchemaGenerator
    {
        private readonly CodeGenerator _codeGenerator;

        /// <summary>
        /// Contains for the ID of each definition the index of its schema.
        /// </summary>
        private readonly Dictionary<int, int> _indexes = new Dictionary<int, int>();

        public SchemaGenerator(CodeGenerator codeGenerator)
        {
            _codeGenerator = codeGenerator;
        }

        public void Run(IEnumerable<IDefinition> definitions)
        {
            var allDefinitions = GetAllDefinitions(definitions);

            for (int i = 0; i < allDefinitions.Count; i++)
            {
                _indexes.Add(GetId(allDefinitions[i]), i);
            }

            _codeGenerator.AddMethod(
                "public void LoadSchemas(global::System.Action<global::System.Type, global::Bon.Serializer.Schemas.Schema> onSchemaLoaded)",
                "{",
                "// Per schema: the schema type, the layout ID, the number of members, and for each member its ID and schema.",
                "var schemas = global::Bon.Serializer.Schemas.Schema.CreateMany([");

            foreach (var definition in allDefinitions)
            {
                AddSchema(definition);
            }

            _codeGenerator.AppendClassBody("]);", "");

            foreach (var definition in allDefinitions.OfType<IGeneratedOnlyDefinition>())
            {
                PushSchema(definition);
            }

            _codeGenerator.AppendClassBody("}");
        }

        private IReadOnlyList<IDefinition> GetAllDefinitions(IEnumerable<IDefinition> definitions)
        {
            var result = new Dictionary<int, IDefinition>();

            AddDefinitionsRecursive(result, definitions);

            return result.Values.ToArray();
        }

        private void AddDefinitionsRecursive(Dictionary<int, IDefinition> definitions, IEnumerable<IDefinition> definitionsToAdd)
        {
            foreach (var definition in definitionsToAdd.Where(definition =>
                !(definition is NativeDefinition) &&
                !definitions.ContainsKey(GetId(definition))))
            {
                definitions.Add(GetId(definition), definition);
                AddDefinitionsRecursive(definitions, definition.GetInnerDefinitions());
            }
        }

        /// <summary>
        /// Adds the numbers that describe the schema, see Schema.CreateMany.
        /// </summary>
        private void AddSchema(IDefinition definition)
        {
            // Schema arguments do not have an ID.
            var members = definition is ICustomDefinition customDefinition
                ? customDefinition.Members.Select(member => (member.Id, member.Definition)).ToArray()
                : definition.GetInnerDefinitions().Select(argument => (Id: 0, Definition: argument)).ToArray();

            var numbers = new[] { (int)definition.SchemaType, GetLayoutId(definition), members.Length }
                .Concat(members.SelectMany(member => new[] { member.Id, GetSchemaNumber(member.Definition) }))
                // Some cultures have a minus sign that is not valid in C#.
                .Select(number => number.ToString(CultureInfo.InvariantCulture));

            _codeGenerator.AppendClassBody($"{string.Join(", ", numbers)}, // {_indexes[GetId(definition)]}: {definition.TypeForWriter}");
        }

        /// <summary>
        /// Returns minus the schema type for a native schema, and otherwise the index of the schema.
        /// </summary>
        private int GetSchemaNumber(IDefinition definition) =>
            definition is NativeDefinition ? -(int)definition.SchemaType : _indexes[GetId(definition)];

        private int GetLayoutId(IDefinition definition)
        {
            // Bookmark 458282233
            // At this moment we can't yet give the schema a "real" layout ID, as we have no way of obtaining one.
            // However, the schema loader (LayoutGrouper) has to follow the members of the schemas, which can be recursive.
            // It refers to a schema by its layout ID.
            // Therefore we generate here a temporary layout ID that can be used to refer to the schema.
            // We generate negative values to make it clear those are not yet the real layout IDs.
            // We base the IDs on the non-nullable version of the definition, as for finding the layout of a schema nullability shouldn't matter.
            return definition is ICustomDefinition ? -_codeGenerator.GetId(definition.TypeNonNullable) : 0;
        }

        private void PushSchema(IDefinition definition)
        {
            _codeGenerator.AppendClassBody(
                $"onSchemaLoaded(typeof({definition.TypeForWriter}), schemas[{_indexes[GetId(definition)]}]);");
        }

        private int GetId(IDefinition definition) => _codeGenerator.GetId(definition.TypeForWriter);
    }
}
