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
                "var isInitialized = false;",
                "",
                "return (global::Bon.Serializer.Deserialization.BonInput input) =>",
                "{");

            if (definition.IsRecursive())
            {
                _codeGenerator.AppendClassBody("global::Bon.Serializer.Serialization.NativeReader.EnsureSufficientStack();");
            }

            // Multiple threads can use this reader. The volatile read and write make sure that a thread that sees that the
            // flag is set, also sees the readers. A reader that seems to be null would mean that the member must not be set.
            _codeGenerator.AppendClassBody(
                "if (!global::System.Threading.Volatile.Read(ref isInitialized))",
                "{");

            for (int i = 0; i < members.Count; i++)
            {
                // The factory is null if the source schema does not contain the member or contains it with an incompatible type.
                // The reader then stays null.
                _codeGenerator.AppendClassBody(
                    $"read{i} = (global::Bon.Serializer.Deserialization.Read<{members[i].Definition.Type}>)createReader{i}?.Invoke();");
            }

            _codeGenerator.AppendClassBody(
                "global::System.Threading.Volatile.Write(ref isInitialized, true);",
                "}");

            // A member that is missing from the source schema, or has an incompatible type there, has no reader.
            // Such a member is never set. The rest of this class calls both cases missing.
            if (definition.HasValidConstructor)
            {
                AddReadWithConstructorArguments(definition);
            }
            else
            {
                AddReadIntoInstance(definition);
            }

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

        /// <summary>
        /// For a type with a constructor that has all members: reads the values and passes them to the constructor.
        /// A constructor parameter of a missing member gets its default value.
        /// </summary>
        private void AddReadWithConstructorArguments(RecordDefinition definition)
        {
            var members = definition.Members;

            for (int i = 0; i < members.Count; i++)
            {
                _codeGenerator.AppendClassBody(
                    $"skip{i}?.Invoke(input);",
                    $"var arg{members[i].ConstructorIndex} = read{i} is null ? {members[i].DefaultArgument ?? "default"} : read{i}(input);");
            }

            _codeGenerator.AppendClassBody("skipRest?.Invoke(input);");

            var arguments = string.Join(", ", Enumerable.Range(0, members.Count).Select(i => $"arg{i}"));
            _codeGenerator.AppendClassBody($"var result = {GetCreation(definition, arguments)};");

            // The required members are also set through their setter.
            for (int i = 0; i < members.Count; i++)
            {
                if (members[i].RequiresInitializer)
                {
                    AddAssignment(definition, i, $"arg{members[i].ConstructorIndex}");
                }
            }
        }

        /// <summary>
        /// For other types: creates the instance and then sets the members that are in the data.
        /// </summary>
        private void AddReadIntoInstance(RecordDefinition definition)
        {
            _codeGenerator.AppendClassBody($"var result = {GetCreation(definition, "")};");

            for (int i = 0; i < definition.Members.Count; i++)
            {
                _codeGenerator.AppendClassBody($"skip{i}?.Invoke(input);");

                if (definition.Members[i].IsVirtual)
                {
                    // There is nothing to set, but the value has to be read.
                    _codeGenerator.AppendClassBody($"read{i}?.Invoke(input);");
                }
                else
                {
                    AddAssignment(definition, i, $"read{i}(input)");
                }
            }

            _codeGenerator.AppendClassBody("skipRest?.Invoke(input);");
        }

        private string GetCreation(RecordDefinition definition, string arguments)
        {
            if (definition.CreatesDefaultValue)
            {
                return $"default({definition.TypeNonNullable})";
            }

            return definition.ConstructorAccessor is null ?
                $"new {definition.TypeNonNullable}({arguments})" :
                $"{_codeGenerator.GetAccessorCall(definition.ConstructorAccessor)}({arguments})";
        }

        /// <summary>
        /// Sets the member of the variable "result", unless the member is missing from the source schema.
        /// </summary>
        /// <param name="index">The index of the member in <see cref="RecordDefinition.Members"/>.</param>
        private void AddAssignment(RecordDefinition definition, int index, string value)
        {
            var member = definition.Members[index];
            var modifier = definition.IsValueType ? "ref " : "";

            var assignment = member.InitAccessor is null ?
                $"result.{member.Identifier} = {value};" :
                $"{_codeGenerator.GetAccessorCall(member.InitAccessor)}({modifier}result, {value});";

            _codeGenerator.AppendClassBody(
                $"if (read{index} is not null)",
                "{",
                assignment,
                "}");
        }
    }
}
