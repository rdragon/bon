using Bon.SourceGeneration.Definitions;
using System.Collections.Generic;

namespace Bon.SourceGeneration.CodeGenerators
{
    internal sealed class CodeGenerator
    {
        private readonly List<string> _class = new List<string>();
        private readonly List<string> _runMethod = new List<string>();
        private readonly List<string> _addConversionsMethod = new List<string>();
        private readonly Dictionary<string, int> _definitionIds = new Dictionary<string, int>();
        private readonly Dictionary<Accessor, string> _accessorNames = new Dictionary<Accessor, string>();
        private bool _newSectionStarting;

        public CodeGenerator(ContextClass contextClass)
        {
            StartClass(contextClass);
        }

        public void StartNewSection() => _newSectionStarting = true;

        public void AddMethod(params string[] lines) => AddMethod((IReadOnlyList<string>)lines);

        public void AddMethod(IReadOnlyList<string> lines)
        {
            _class.AddEmptyLine();
            _class.AddRange(lines);
        }

        public void AppendClassBody(params string[] lines) => _class.AddRange(lines);

        public void AddStatement(params string[] lines)
        {
            if (_newSectionStarting)
            {
                _runMethod.AddEmptyLine();
                _newSectionStarting = false;
            }

            _runMethod.AddRange(lines);
        }

        public void AddConversion(string statement) => _addConversionsMethod.Add(statement);

        private void StartClass(ContextClass contextClass)
        {
            AppendClassBody(
                "#nullable disable",
                "// The generated code has to use the types and members of the user, also if they have the Obsolete attribute.",
                "#pragma warning disable CS0612, CS0618",
                "",
                "// v3",
                "using System;",
                "using System.Collections.Generic;",
                "using System.IO;",
                "using System.Linq;",
                "using System.Threading;",
                "using System.Threading.Tasks;",
                "using Bon.Serializer;",
                "using Bon.Serializer.Schemas;",
                "using Bon.Serializer.Serialization;",
                "using Bon.Serializer.Deserialization;",
                "",
                contextClass.NamespaceName is null ? "" : $"namespace {contextClass.NamespaceName};",
                "",
                $"sealed partial {(contextClass.IsRecord ? "record" : "class")} {contextClass.ClassName} : global::Bon.Serializer.IBonSerializerContext",
                "{",
                "/// <summary>",
                "/// The code that the source generator has generated for this class. The serializer uses this property.",
                "/// </summary>",
                "public global::Bon.Serializer.ISourceGenerationContext SourceGenerationContext => MySourceGenerationContext.Default;",
                "",
                "private sealed class MySourceGenerationContext : global::Bon.Serializer.ISourceGenerationContext",
                "{",
                "private const byte NULL = 255;",
                "private const byte NOT_NULL = 254;",
                "",
                "public static MySourceGenerationContext Default { get; } = new();");
        }

        /// <summary>
        /// Returns how to call the method of the accessor, and adds the accessor to the class if needed.
        /// </summary>
        public string GetAccessorCall(Accessor accessor)
        {
            if (!_accessorNames.TryGetValue(accessor, out var name))
            {
                name = $"Accessor{_accessorNames.Count + 1}";
                _accessorNames.Add(accessor, name);
            }

            return $"{name}{accessor.TypeArguments}.{Accessor.MethodName}";
        }

        private void AddAccessors()
        {
            foreach (var pair in _accessorNames)
            {
                var accessor = pair.Key;

                AddMethod(
                    $"private static class {pair.Value}{accessor.TypeParameters}{accessor.Constraints}",
                    "{",
                    accessor.Attribute,
                    accessor.Signature,
                    "}");
            }
        }

        private void EndClass()
        {
            AddAccessors();
            AddMethod("public void Run(global::Bon.Serializer.BonFacade bonFacade)", "{");
            _class.AddRange(_runMethod);
            AppendClassBody("}");
            AddMethod("public void AddConversions(global::Bon.Serializer.ConversionFacade conversionFacade)", "{");
            _class.AddRange(_addConversionsMethod);
            AppendClassBody("}", "}", "}");
        }

        public IReadOnlyList<string> Build()
        {
            EndClass();

            return _class;
        }

        public int GetId(IDefinition definition) => GetId(definition.Type);

        public int GetId(string type)
        {
            if (!_definitionIds.TryGetValue(type, out var id))
            {
                id = _definitionIds.Count + 1;
                _definitionIds[type] = id;
            }

            return id;
        }
    }
}
