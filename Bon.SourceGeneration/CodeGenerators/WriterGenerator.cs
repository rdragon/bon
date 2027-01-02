using Bon.SourceGeneration.Definitions;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Bon.SourceGeneration.CodeGenerators
{
    /// <summary>
    /// Generates source code that can serialize:
    /// 1. every type that has a BonObject attribute,
    /// 2. enums without this attribute that are used inside at least one type with a BonObject attribute.
    /// </summary>
    internal sealed class WriterGenerator
    {
        private readonly CodeGenerator _codeGenerator;

        public WriterGenerator(CodeGenerator codeGenerator)
        {
            _codeGenerator = codeGenerator;
        }

        private readonly HashSet<string> _writtenMethods = new HashSet<string>();

        public void Run(IEnumerable<IDefinition> definitions)
        {
            _codeGenerator.StartNewSection();

            foreach (var definition in definitions)
            {
                GetId(definition);
            }
        }

        private int GetId(IDefinition definition)
        {
            var id = _codeGenerator.GetId(definition.TypeNonNullable);
            var methodName = GetMethodName(definition, id);

            if (_writtenMethods.Add(methodName))
            {
                AddWriteMethod(definition, id);
                AddMethodToStore(definition, methodName);
            }

            return id;
        }

        private void AddMethodToStore(IDefinition definition, string methodName)
        {
            if (definition.IsReferenceType && !definition.IsNullable)
            {
                return;
            }

            // A delegate of a static method is slower than a lambda, and the JIT compiler cannot inline it.
            // For a struct this makes a big difference, because it has to be copied.
            var writer = definition.IsValueType ? $"static (writer, value) => {methodName}(writer, value)" : methodName;

            // Without "new" the C# compiler generates more code, which stores the delegate of a static method for the next time.
            // The JIT compiler would have to compile that code as well, although it only runs once.
            _codeGenerator.AddStatement(
                $"bonFacade.AddWriter(typeof({definition.TypeForWriter}), " +
                $"new global::System.Action<global::Bon.Serializer.Serialization.BonWriter, {definition.TypeForWriter}>({writer}));");
        }

        private void AddWriteMethod(IDefinition definition, int id)
        {
            switch (definition)
            {
                case EnumDefinition enumDefinition:
                    AddWriteMethod(enumDefinition, id);
                    break;

                case RecordDefinition recordDefinition:
                    AddWriteMethod(recordDefinition, id);
                    break;

                case UnionDefinition unionDefinition:
                    AddWriteMethod(unionDefinition, id);
                    break;

                case ArrayDefinition arrayDefinition:
                    AddWriteMethod(arrayDefinition, id);
                    break;

                case DictionaryDefinition dictionaryDefinition:
                    AddWriteMethod(dictionaryDefinition, id);
                    break;

                case TupleDefinition tupleDefinition:
                    AddWriteMethod(tupleDefinition, id);
                    break;

                default:
                    throw new ArgumentException($"Cannot handle '{definition}'.", nameof(definition));
            }
        }

        private void AddWriteMethod(EnumDefinition definition, int id)
        {
            var method = StartWriteMethod(id, definition, "value");

            method.Add(Write($"({definition.UnderlyingDefinition.Type})value", definition.UnderlyingDefinition));

            AddMethod(method);
        }

        private void AddWriteMethod(RecordDefinition definition, int id)
        {
            // See bookmark 831853187 for all places where a record is serialized/deserialized.

            if (definition.IsNullable)
            {
                AddWriteMethodForNullableRecord(definition, id);
            }
            else
            {
                AddWriteMethodForRecord(definition, id);
            }
        }

        private void AddWriteMethodForNullableRecord(RecordDefinition definition, int id)
        {
            var method = StartWriteMethod(id, definition, "maybeValue");

            method.Add($"if (maybeValue is not {{ }} value)");
            method.Add("{");
            WriteNull(method);
            method.Add("return;");
            method.Add("}");

            if (definition.IsReferenceType)
            {
                // Without this check the members of a derived class would silently be lost.
                // The non-nullable writer does not need the check, because the writer of a union has already checked the type.
                method.Add($"if (value.GetType() != typeof({definition.Type}))");
                method.Add("{");
                method.Add($"global::Bon.Serializer.Serialization.NativeSerializer.ThrowDerivedType(value, typeof({definition.Type}));");
                method.Add("}");
            }

            WriteNotNull(method);
            method.AddEmptyLine();

            method.Add(Write("value", definition.SwapNullability()));

            AddMethod(method);
        }

        private void WriteNull(List<string> method) => WriteByte(method, "NULL");

        private void WriteNotNull(List<string> method) => WriteByte(method, "NOT_NULL");

        private void WriteByte(List<string> method, string value)
        {
            method.Add($"global::Bon.Serializer.Serialization.NativeSerializer.WriteByte(writer, {value});");
        }

        private void AddWriteMethodForRecord(RecordDefinition definition, int id)
        {
            var method = StartWriteMethod(id, definition, "value");

            if (definition.IsRecursive())
            {
                method.Add("global::Bon.Serializer.Serialization.BonWriter.EnsureSufficientStack();");
            }

            WriteMembers(method, definition);

            AddMethod(method);
        }

        private void WriteMembers(List<string> method, RecordDefinition definition)
        {
            WriteValues(method, definition.Members
                .Select(member => (member.IsVirtual ? "null" : $"value.{member.Identifier}", member.Definition))
                .ToArray());
        }

        private void WriteValues(List<string> method, IReadOnlyList<(string Argument, IDefinition Definition)> values)
        {
            method.AddRange(FixedWidth.HandleValues(values, "writer", Write, WriteFixedWidth));
        }

        private static string WriteFixedWidth(string argument, IDefinition definition, string bytes)
        {
            return definition is EnumDefinition enumDefinition
                ? WriteFixedWidth($"({enumDefinition.UnderlyingDefinition.Type}){argument}", enumDefinition.UnderlyingDefinition, bytes)
                : $"{((NativeDefinition)definition).GetWriteMethodName()}({bytes}, {argument});";
        }

        private void AddWriteMethod(UnionDefinition definition, int id)
        {
            // See bookmark 628227999 for all places where a union is serialized/deserialized.

            var method = StartWriteMethod(id, definition, "value");

            AddNullCheck(method, "value");

            method.Add("switch (value)");
            method.Add("{");

            foreach (var member in definition.Members)
            {
                var type = member.Definition.TypeNonNullable;

                // A class also matches the cases of its base classes. Without the type check the members of a class that has not been
                // registered would silently be lost if one of its base classes is registered.
                var typeCheck = member.Definition.IsReferenceType ? $" when obj.GetType() == typeof({type})" : "";

                method.Add($"case {type} obj{typeCheck}:");
                method.Add($"global::Bon.Serializer.Serialization.IntSerializer.Write(writer, {member.Id});");
                method.Add(Write("obj", member.Definition));
                method.Add("break;");
                method.AddEmptyLine();
            }

            method.Add($"default:");
            method.Add($"throw new global::System.InvalidOperationException($\"Cannot serialize '{{value.GetType()}}' as '{{typeof({definition.Type})}}' because this type has not been registered via the [BonDerivedType] attribute.\");");
            method.Add("}");

            AddMethod(method);
        }

        private void AddWriteMethod(ArrayDefinition definition, int id)
        {
            // See bookmark 791351735 for all places where an array is serialized/deserialized.

            var method = StartWriteMethod(id, definition, "values");

            if (FixedWidth.IsNumber(definition.ElementDefinition) && definition.CollectionType != CollectionType.Set)
            {
                method.Add($"global::Bon.Serializer.Serialization.NativeSerializer.WriteNumbers<{definition.ElementDefinition.Type}>(writer, values);");
                AddMethod(method);

                return;
            }

            if (definition.ElementDefinition is NativeDefinition native && native.IsNullableNumber && definition.CollectionType != CollectionType.Set)
            {
                method.Add($"global::Bon.Serializer.Serialization.NativeSerializer.WriteNullableNumbers<{native.TypeNonNullable}>(writer, values);");
                AddMethod(method);

                return;
            }

            AddNullCheck(method, "values");

            if (definition.CollectionType == CollectionType.Set)
            {
                WriteElements(method, "Set", "values", "value", () => method.Add(Write("value", definition.ElementDefinition)));
                AddMethod(method);

                return;
            }

            var values = "values";

            if (definition.CollectionType == CollectionType.IEnumerable)
            {
                method.Add("var array = global::System.Linq.Enumerable.ToArray(values);");
                values = "array";
            }

            var countMember = definition.CollectionType == CollectionType.List ? "Count" : "Length";
            method.Add($"var count = {values}.{countMember};");
            method.Add($"global::Bon.Serializer.Serialization.IntSerializer.Write(writer, count);");

            method.Add("for (var i = 0; i < count; i++)");
            method.Add("{");
            method.Add(Write($"{values}[i]", definition.ElementDefinition));
            method.Add("}");

            AddMethod(method);
        }

        private void AddWriteMethod(DictionaryDefinition definition, int id)
        {
            // See bookmark 662741575 for all places where a dictionary is serialized/deserialized.
            // A dictionary is serialized as an array of key/value tuples.

            var method = StartWriteMethod(id, definition, "dictionary");

            AddNullCheck(method, "dictionary");

            WriteElements(method, "Dictionary", "dictionary", "(key, value)", () =>
            {
                method.Add(Write("key", definition.KeyDefinition));
                method.Add(Write("value", definition.ValueDefinition));
            });

            AddMethod(method);
        }

        private void AddWriteMethod(TupleDefinition definition, int id)
        {
            // See bookmark 747115664 for all places where a tuple is serialized/deserialized.

            var method = StartWriteMethod(id, definition, "tuple");

            if (definition.IsNullable)
            {
                method.Add("if (tuple is null)");
                method.Add("{");
                WriteNull(method);
                method.Add("return;");
                method.Add("}");
                WriteNotNull(method);
            }

            var dotValue = definition.IsNullable ? ".Value" : "";
            var items = definition.ItemNames.Zip(definition.GetInnerDefinitions(), (name, item) => ($"tuple{dotValue}.{name}", item));
            WriteValues(method, items.ToArray());

            AddMethod(method);
        }

        /// <summary>
        /// Writes null and returns if the collection or union is null.
        /// </summary>
        private static void AddNullCheck(List<string> method, string variable)
        {
            method.Add($"if ({variable} is null)");
            method.Add("{");
            method.Add("global::Bon.Serializer.Serialization.IntSerializer.WriteNull(writer);");
            method.Add("return;");
            method.Add("}");
            method.AddEmptyLine();
        }

        /// <summary>
        /// Writes the count and the elements of a collection that does not support an indexer.
        /// </summary>
        private static void WriteElements(List<string> method, string kind, string collection, string element, Action writeElement)
        {
            method.Add($"var count = {collection}.Count;");
            method.Add("global::Bon.Serializer.Serialization.IntSerializer.Write(writer, count);");
            method.Add("var actualCount = 0;");
            method.AddEmptyLine();
            method.Add($"foreach (var {element} in {collection})");
            method.Add("{");
            writeElement();
            method.Add("actualCount++;");
            method.Add("}");
            method.AddEmptyLine();
            method.Add("if (actualCount != count)");
            method.Add("{");
            method.Add($"throw new global::System.InvalidOperationException(\"{kind} was modified.\");");
            method.Add("}");
        }

        private static List<string> StartWriteMethod(int id, IDefinition definition, string parameterName) =>
            new List<string> { $"public static void {GetMethodName(definition, id)}(global::Bon.Serializer.Serialization.BonWriter writer, {definition.Type} {parameterName})", "{" };

        /// <param name="lines">The lines of a method, but without the closing brace.</param>
        private void AddMethod(IReadOnlyList<string> lines)
        {
            _codeGenerator.AddMethod(lines);
            _codeGenerator.AppendClassBody("}");
        }

        private string Write(string argument, IDefinition definition)
        {
            var methodName = definition is NativeDefinition native ? native.GetWriteMethodName() : GetMethodName(definition, GetId(definition));

            return $"{methodName}(writer, {argument});";
        }

        private static string GetMethodName(IDefinition definition, int id)
        {
            var prefix = definition.IsNullable ? "WriteNullable" : "Write";
            return prefix + id;
        }
    }
}
