using Bon.SourceGeneration.Definitions;
using System.Collections.Generic;
using System.Linq;

namespace Bon.SourceGeneration.CodeGenerators
{
    /// <summary>
    /// Generates a reader factory for each record (for values types even two).
    /// These reader factories are used by the Bon serializer when deserializing a record that was serialized using an "unexpected" schema.
    /// </summary>
    internal sealed class ReaderFactoryGenerator
    {
        private readonly CodeGenerator _codeGenerator;

        public ReaderFactoryGenerator(CodeGenerator codeGenerator)
        {
            _codeGenerator = codeGenerator;
        }

        public void Run(IEnumerable<RecordDefinition> definitions)
        {
            _codeGenerator.StartNewSection();
            var index = 0;

            foreach (var definition in definitions)
            {
                if (definition.IsReferenceType && !definition.IsNullable)
                {
                    continue;
                }

                AddReaderFactory(definition, index);
                index++;
            }
        }

        private void AddReaderFactory(RecordDefinition definition, int index)
        {
            var members = definition.Members;

            var parameters = Enumerable.Range(0, members.Count)
                .SelectMany(i => new[] {
                    $"global::System.Action<global::Bon.Serializer.Deserialization.BonInput> skip{i}",
                    $"global::System.Func<global::System.Delegate> createReader{i}" })
                .Concat(new[] { "global::System.Action<global::Bon.Serializer.Deserialization.BonInput> skipRest" });

            var parameterText = string.Join(", ", parameters);
            var methodName = $"CreateReader{index}";

            _codeGenerator.AddMethod(
                $"private static global::Bon.Serializer.Deserialization.Read<{definition.Type}> {methodName}({parameterText})",
                "{");

            for (int i = 0; i < members.Count; i++)
            {
                _codeGenerator.AppendClassBody(
                    $"global::Bon.Serializer.Deserialization.Read<{members[i].Definition.Type}> read{i} = null!;");
            }

            _codeGenerator.AppendClassBody(
                "",
                "return (global::Bon.Serializer.Deserialization.BonInput input) =>",
                "{");

            if (definition.IsRecursive())
            {
                _codeGenerator.AppendClassBody("global::Bon.Serializer.Serialization.NativeReader.EnsureSufficientStack();");
            }

            if (members.Count > 0)
            {
                _codeGenerator.AppendClassBody(
                    $"if (read{members.Count - 1} is null)",
                    "{");

                for (int i = 0; i < members.Count; i++)
                {
                    _codeGenerator.AppendClassBody(
                        $"read{i} = (global::Bon.Serializer.Deserialization.Read<{members[i].Definition.Type}>)createReader{i}();");
                }

                _codeGenerator.AppendClassBody(
                    "}");
            }

            for (int i = 0; i < members.Count; i++)
            {
                _codeGenerator.AppendClassBody(
                    $"skip{i}?.Invoke(input);",
                    $"var arg{members[i].ConstructorIndex} = read{i}(input);");
            }

            var argText = string.Join(", ", Enumerable.Range(0, members.Count).Select(i => $"arg{i}"));

            _codeGenerator.AppendClassBody(
                "skipRest?.Invoke(input);",
                $"var result = {definition.GetLongConstructorName(_codeGenerator)}({argText});");

            if (definition.HasOnDeserialized)
            {
                _codeGenerator.AppendClassBody("result.OnDeserialized();");
            }

            _codeGenerator.AppendClassBody(
                "return result;",
                "};",
                "}");

            _codeGenerator.AddStatement($"bonFacade.AddReaderFactory(typeof({definition.Type}), (global::System.Delegate){methodName});");
        }
    }
}
