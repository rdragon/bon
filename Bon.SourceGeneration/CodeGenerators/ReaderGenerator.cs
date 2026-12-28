using Bon.SourceGeneration.Definitions;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Bon.SourceGeneration.CodeGenerators
{
    /// <summary>
    /// Generates source code that can deserialize every type that has a BonObject attribute.
    /// However these deserializers can only handle input with exactly the right schema.
    /// </summary>
    internal sealed class ReaderGenerator
    {
        /// <summary>
        /// The same as BonReader.MaxTakeCount.
        /// </summary>
        private const int MaxTakeCount = 256;

        private readonly CodeGenerator _codeGenerator;

        private readonly HashSet<string> _writtenMethods = new HashSet<string>();

        public ReaderGenerator(CodeGenerator codeGenerator)
        {
            _codeGenerator = codeGenerator;
        }

        public void Run(IEnumerable<IDefinition> definitions)
        {
            _codeGenerator.StartNewSection();

            foreach (var definition in definitions)
            {
                var id = GetId(definition);

                if (definition.IsReferenceType && !definition.IsNullable)
                {
                    continue;
                }

                _codeGenerator.AddStatement(
                    $"bonFacade.AddDeserializer(" +
                    $"typeof({definition.TypeForWriter}), " +
                    $"(global::Bon.Serializer.Deserialization.Read<{definition.Type}>){GetMethodName(definition.IsNullable, id)});");

                if (IsNonNullableStruct(definition))
                {
                    _codeGenerator.AddStatement($"bonFacade.AddElementsReader<{definition.Type}>(ReadElements{id});");
                }
            }
        }

        private int GetId(IDefinition definition)
        {
            var id = _codeGenerator.GetId(definition.TypeNonNullable);

            if (_writtenMethods.Add(definition.TypeForWriter))
            {
                AddReadMethod(definition, id);
            }

            return id;
        }

        private void AddReadMethod(IDefinition definition, int id)
        {
            switch (definition)
            {
                case EnumDefinition enumDefinition:
                    AddReadMethod(enumDefinition, id);
                    break;

                case RecordDefinition recordDefinition:
                    AddReadMethod(recordDefinition, id);
                    break;

                case UnionDefinition unionDefinition:
                    AddReadMethod(unionDefinition, id);
                    break;

                case ArrayDefinition arrayDefinition:
                    AddReadMethod(arrayDefinition, id);
                    break;

                case DictionaryDefinition dictionaryDefinition:
                    AddReadMethod(dictionaryDefinition, id);
                    break;

                case ITupleDefinition tupleDefinition:
                    AddReadMethod(tupleDefinition, id);
                    break;

                default:
                    throw new ArgumentException($"Cannot handle '{definition}'.", nameof(definition));
            }
        }

        private void AddReadMethod(EnumDefinition definition, int id)
        {
            var method = StartReadMethod(id, definition);
            method.Add($"return ({definition.Type}){Read(definition.UnderlyingDefinition)};");
            AddMethod(method);
        }

        private void AddReadMethod(RecordDefinition definition, int id)
        {
            // See bookmark 831853187 for all places where a record is serialized/deserialized.

            if (definition.IsNullable)
            {
                AddReadMethodForNullableRecord(definition, id);
            }
            else if (IsNonNullableStruct(definition))
            {
                AddReadMethodsForStruct(definition, id);
            }
            else
            {
                AddReadMethodForRecord(definition, id);
            }
        }

        private static bool IsNonNullableStruct(IDefinition definition) =>
            definition is RecordDefinition && !definition.IsReferenceType && !definition.IsNullable;

        private static string ReadByte() => "global::Bon.Serializer.Serialization.NativeSerializer.ReadByte(input.Reader)";

        private void AddReadMethodForNullableRecord(RecordDefinition definition, int id)
        {
            var method = StartReadMethod(id, definition);

            method.Add($"return {ReadByte()} == NULL ? null : {Read(id, false)};");

            AddMethod(method);
        }

        private void AddReadMethodForRecord(RecordDefinition definition, int id)
        {
            var method = StartReadMethod(id, definition);
            ReadMembers(method, definition, "var result");
            method.Add("return result;");
            AddMethod(method);
        }

        /// <summary>
        /// A returned struct is copied. That is slow right after its members have been set, because the processor has to wait until all
        /// of them have been stored. So the elements of an array are directly written to the array, by using an out parameter.
        /// </summary>
        private void AddReadMethodsForStruct(RecordDefinition definition, int id)
        {
            var readToMethod = new List<string>
            {
                $"private static void Read{id}(global::Bon.Serializer.Deserialization.BonInput input, out {definition.Type} result)",
                "{",
            };

            ReadMembers(readToMethod, definition, "result");
            AddMethod(readToMethod);

            var readMethod = StartReadMethod(id, definition);
            readMethod.Add($"Read{id}(input, out var result);");
            readMethod.Add("return result;");
            AddMethod(readMethod);

            AddMethod(new List<string>
            {
                $"private static void ReadElements{id}(global::Bon.Serializer.Deserialization.BonInput input, global::System.Span<{definition.Type}> elements)",
                "{",
                "for (var i = 0; i < elements.Length; i++)",
                "{",
                $"Read{id}(input, out elements[i]);",
                "}",
            });
        }

        private void ReadMembers(List<string> method, RecordDefinition definition, string result)
        {
            if (definition.IsRecursive())
            {
                method.Add("global::Bon.Serializer.Serialization.NativeReader.EnsureSufficientStack();");
            }

            ReadValues(method, definition.Members.Select(member => ($"arg{member.ConstructorIndex}", member.Definition)).ToArray());

            method.AddEmptyLine();
            method.Add($"{result} = {definition.GetConstructorCall(_codeGenerator)};");

            if (definition.HasOnDeserialized)
            {
                method.Add("result.OnDeserialized();");
            }
        }

        /// <summary>
        /// Reads consecutive values and assigns them to variables.
        /// If multiple values in a row have a fixed width, then the bytes of these values are taken from the reader all at once,
        /// which is faster than reading the values one by one.
        /// </summary>
        private void ReadValues(List<string> method, IReadOnlyList<(string Variable, IDefinition Definition)> values)
        {
            for (var i = 0; i < values.Count;)
            {
                var end = i;
                var totalWidth = 0;

                while (end < values.Count && GetFixedWidth(values[end].Definition) is int width && totalWidth + width <= MaxTakeCount)
                {
                    totalWidth += width;
                    end++;
                }

                if (end - i < 2)
                {
                    method.Add($"var {values[i].Variable} = {Read(values[i].Definition)};");
                    i++;
                    continue;
                }

                var bytes = $"bytes{i}";
                method.Add($"var {bytes} = input.Reader.Take({totalWidth});");

                for (var offset = 0; i < end; i++)
                {
                    var (variable, definition) = values[i];
                    method.Add($"var {variable} = {ReadFixedWidth(definition, $"{bytes}.Slice({offset})")};");
                    offset += GetFixedWidth(definition).Value;
                }
            }
        }

        private static int? GetFixedWidth(IDefinition definition)
        {
            switch (definition)
            {
                case NativeDefinition native: return native.FixedWidth;
                case EnumDefinition enumDefinition: return GetFixedWidth(enumDefinition.UnderlyingDefinition);
                default: return null;
            }
        }

        private static string ReadFixedWidth(IDefinition definition, string bytes)
        {
            return definition is EnumDefinition enumDefinition
                ? $"({definition.Type}){ReadFixedWidth(enumDefinition.UnderlyingDefinition, bytes)}"
                : $"{GetReadMethodName((NativeDefinition)definition)}({bytes})";
        }

        private void AddReadMethod(ArrayDefinition definition, int id)
        {
            var method = StartReadMethod(id, definition);

            method.Add($"if (global::Bon.Serializer.Serialization.IntSerializer.ReadCount(input.Reader) is not int count) return null;");

            if (definition.ElementDefinition is NativeDefinition native && native.IsFixedWidthNumber && definition.ReadCollectionType != ReadCollectionType.HashSet)
            {
                method.Add($"return input.Reader.ReadNumber{definition.ReadCollectionType}<{definition.ElementDefinition.Type}>(count);");
                AddMethod(method);

                return;
            }

            method.Add($"var values = {definition.GetConstructor("count")};");

            if (IsNonNullableStruct(definition.ElementDefinition) && definition.ReadCollectionType != ReadCollectionType.HashSet)
            {
                var elements = "values";

                if (definition.ReadCollectionType == ReadCollectionType.List)
                {
                    method.Add("global::System.Runtime.InteropServices.CollectionsMarshal.SetCount(values, count);");
                    elements = "global::System.Runtime.InteropServices.CollectionsMarshal.AsSpan(values)";
                }

                method.Add($"ReadElements{GetId(definition.ElementDefinition)}(input, {elements});");
                method.Add("return values;");
                AddMethod(method);

                return;
            }

            method.Add("for (var i = 0; i < count; i++)");
            method.Add("{");

            if (definition.ReadCollectionType == ReadCollectionType.Array)
            {
                method.Add($"values[i] = {Read(definition.ElementDefinition)};");
            }
            else if (definition.ReadCollectionType == ReadCollectionType.List || definition.ReadCollectionType == ReadCollectionType.HashSet)
            {
                method.Add($"values.Add({Read(definition.ElementDefinition)});");
            }
            else
            {
                throw new InvalidOperationException();
            }

            method.Add("}");
            method.AddEmptyLine();
            method.Add("return values;");

            AddMethod(method);
        }

        private void AddReadMethod(DictionaryDefinition definition, int id)
        {
            // See bookmark 662741575 for all places where a dictionary is serialized/deserialized.
            // A dictionary is serialized as an array of key/value tuples.

            var method = StartReadMethod(id, definition);

            method.Add($"if (global::Bon.Serializer.Serialization.IntSerializer.ReadCount(input.Reader) is not int count) return null;");

            method.Add($"var dictionary = {definition.GetConstructor("count")};");
            method.Add("for (var i = 0; i < count; i++)");
            method.Add("{");

            method.Add($"var key = {Read(definition.KeyDefinition)};");
            method.Add($"var value = {Read(definition.ValueDefinition)};");

            if (definition.KeyDefinition.IsNullable)
            {
                method.Add("if (key == null) throw new global::Bon.Serializer.DeserializationFailedException(\"A dictionary key is null.\");");
            }

            method.Add("dictionary[key] = value;");

            method.Add("}");
            method.AddEmptyLine();
            method.Add("return dictionary;");

            AddMethod(method);
        }

        private void AddReadMethod(ITupleDefinition definition, int id)
        {
            var method = StartReadMethod(id, definition);

            if (definition.IsNullable)
            {
                method.Add($"if ({ReadByte()} == NULL) return null;");
            }

            var items = definition.GetInnerDefinitions().Select((item, i) => (Name: $"item{i + 1}", item)).ToArray();
            ReadValues(method, items);

            method.AddEmptyLine();
            method.Add($"return ({string.Join(", ", items.Select(item => item.Name))});");

            AddMethod(method);
        }

        private void AddReadMethod(UnionDefinition definition, int id)
        {
            var method = StartReadMethod(id, definition);

            method.Add($"return (global::Bon.Serializer.Serialization.IntSerializer.Read(input.Reader) is int id) ? ReadNow{id}(input, id) : null;");

            AddMethod(method);
            AddReadNowMethod(definition, id);
        }

        private void AddReadNowMethod(UnionDefinition definition, int id)
        {
            var method = StartReadNowMethod(id, definition.Type);
            method.Add("return id switch");
            method.Add("{");

            foreach (var member in definition.Members)
            {
                method.Add($"{member.Id} => {Read(member.Definition)},");
            }

            method.Add("_ => throw new global::System.InvalidOperationException(),");
            method.Add("};");

            AddMethod(method);
        }

        private static List<string> StartReadMethod(int id, IDefinition definition) =>
            new List<string> { $"private static {definition.Type} {GetMethodName(definition.IsNullable, id)}(global::Bon.Serializer.Deserialization.BonInput input)", "{" };

        private static List<string> StartReadNowMethod(int id, string type) =>
            new List<string> { $"private static {type} ReadNow{id}(global::Bon.Serializer.Deserialization.BonInput input, int id)", "{" };

        private void AddMethod(IReadOnlyList<string> lines)
        {
            _codeGenerator.AddMethod(lines);
            _codeGenerator.AppendClassBody("}");
        }

        private string Read(IDefinition definition)
        {
            switch (definition)
            {
                case NativeDefinition native:
                    return $"{GetReadMethodName(native)}(input.Reader)";

                default:
                    return Read(GetId(definition), definition.IsNullable);
            }
        }

        private static string GetReadMethodName(NativeDefinition native) =>
            $"global::Bon.Serializer.Serialization.NativeSerializer.Read{native.TypeAlphanumeric}";

        private string Read(int id, bool isNullable) => $"{GetMethodName(isNullable, id)}(input)";

        private static string GetMethodName(bool isNullable, int id) => (isNullable ? "ReadNullable" : "Read") + id;
    }
}
