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
                    $"new global::Bon.Serializer.Deserialization.Read<{definition.Type}>({GetMethodName(definition.IsNullable, id)}));");

                if (IsNonNullableStruct(definition))
                {
                    _codeGenerator.AddStatement(
                        $"bonFacade.AddElementsReader(new global::Bon.Serializer.Deserialization.ReadElements<{definition.Type}>(ReadElements{id}));");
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

                case TupleDefinition tupleDefinition:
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
                method.Add("global::Bon.Serializer.Serialization.BonReader.EnsureSufficientStack();");
            }

            ReadValues(method, definition.Members.Select(member => ($"arg{member.ConstructorIndex}", member.Definition)).ToArray());

            method.AddEmptyLine();

            // If a member has an initializer such as "= []", then the list of the initializer is created and immediately replaced, which
            // costs 32 bytes. Filling that list instead would avoid this, and would help most for objects with many empty or short lists.
            // It is not done because the list can already contain elements or be shared with other objects, and because always setting
            // a new value is a simpler rule. A type can avoid the cost by not having the initializer.
            method.Add($"{result} = {definition.GetConstructorCall()};");

            if (definition.HasOnDeserialized)
            {
                method.Add("result.OnDeserialized();");
            }
        }

        /// <summary>
        /// Reads consecutive values and assigns them to variables.
        /// </summary>
        private void ReadValues(List<string> method, IReadOnlyList<(string Variable, IDefinition Definition)> values)
        {
            method.AddRange(FixedWidth.HandleValues(
                values,
                "input.Reader",
                (variable, definition) => $"var {variable} = {Read(definition)};",
                (variable, definition, bytes) => $"var {variable} = {ReadFixedWidth(definition, bytes)};"));
        }

        private static string ReadFixedWidth(IDefinition definition, string bytes)
        {
            return definition is EnumDefinition enumDefinition
                ? $"({definition.Type}){ReadFixedWidth(enumDefinition.UnderlyingDefinition, bytes)}"
                : $"{GetReadMethodName((NativeDefinition)definition)}({bytes})";
        }

        private void AddReadMethod(ArrayDefinition definition, int id)
        {
            // See bookmark 791351735 for all places where an array is serialized/deserialized.

            var method = StartReadMethod(id, definition);

            method.Add($"if (global::Bon.Serializer.Serialization.IntSerializer.ReadCount(input.Reader) is not int count) return null;");

            // An empty array is also allocated, which costs 24 bytes. Returning Array.Empty if the count is 0 would avoid this, and makes
            // reading objects of which all arrays are empty about 25% faster. It is not done because the extra check makes reading objects
            // with short arrays that are not empty about 4% slower, and those are more common. It would be faster if at least about a third
            // of the arrays are empty.

            if (FixedWidth.IsNumber(definition.ElementDefinition) && definition.ReadCollectionType != ReadCollectionType.HashSet)
            {
                var methodName = definition.ReadCollectionType == ReadCollectionType.List ? "ReadNumberList" : "ReadNumberArray";

                method.Add($"return input.Reader.{methodName}<{definition.ElementDefinition.Type}>(count);");
                AddMethod(method);

                return;
            }

            if (definition.ReadCollectionType == ReadCollectionType.HashSet)
            {
                method.Add("if (global::Bon.Serializer.Deserialization.CollisionLimiter.CanExceedLimit(input, count))");
                method.Add("{");
                method.Add($"return global::Bon.Serializer.Deserialization.CollisionLimiter.ReadSet<{definition.ElementDefinition.Type}>(input, count, static input => {Read(definition.ElementDefinition)});");
                method.Add("}");
                method.AddEmptyLine();
            }

            method.Add($"var values = {definition.GetConstructor("count")};");

            // This makes reading many unpredictable integers much faster. Reading them one by one would be faster for a collection with only
            // a few elements, if almost all integers are null, and if almost all have the same size from two to five bytes and almost none
            // are null.
            // Doing the same for float? and double? is about 5% slower, because these are not read without branches.
            var nullableInteger = definition.ElementDefinition is NativeDefinition native && native.IsNullableNumber &&
                native.SchemaType != SchemaType.FractionalNumber ? native : null;

            if ((IsNonNullableStruct(definition.ElementDefinition) || nullableInteger != null) && definition.ReadCollectionType != ReadCollectionType.HashSet)
            {
                var elements = "values";

                if (definition.ReadCollectionType == ReadCollectionType.List)
                {
                    method.Add("global::System.Runtime.InteropServices.CollectionsMarshal.SetCount(values, count);");
                    elements = "global::System.Runtime.InteropServices.CollectionsMarshal.AsSpan(values)";
                }

                method.Add(nullableInteger is null
                    ? $"ReadElements{GetId(definition.ElementDefinition)}(input, {elements});"
                    : $"global::Bon.Serializer.Serialization.NativeSerializer.ReadNullableIntegers<{nullableInteger.TypeNonNullable}>(input.Reader, {elements});");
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
            else
            {
                method.Add($"values.Add({Read(definition.ElementDefinition)});");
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

            method.Add("if (global::Bon.Serializer.Deserialization.CollisionLimiter.CanExceedLimit(input, count))");
            method.Add("{");
            method.Add($"return global::Bon.Serializer.Deserialization.CollisionLimiter.ReadDictionary<{definition.KeyDefinition.Type}, {definition.ValueDefinition.Type}>(input, count, static input => ({Read(definition.KeyDefinition)}, {Read(definition.ValueDefinition)}));");
            method.Add("}");
            method.AddEmptyLine();
            method.Add($"var dictionary = {definition.GetConstructor("count")};");
            method.Add("for (var i = 0; i < count; i++)");
            method.Add("{");

            method.Add($"var key = {Read(definition.KeyDefinition)};");
            method.Add($"var value = {Read(definition.ValueDefinition)};");

            if (definition.KeyDefinition.IsNullable)
            {
                method.Add("if (key is null) throw new global::Bon.Serializer.DeserializationFailedException(\"A dictionary key is null.\");");
            }

            method.Add("dictionary[key] = value;");

            method.Add("}");
            method.AddEmptyLine();
            method.Add("return dictionary;");

            AddMethod(method);
        }

        private void AddReadMethod(TupleDefinition definition, int id)
        {
            // See bookmark 747115664 for all places where a tuple is serialized/deserialized.

            var method = StartReadMethod(id, definition);

            if (definition.IsNullable)
            {
                method.Add($"if ({ReadByte()} == NULL) return null;");
            }

            var items = definition.GetInnerDefinitions().Select((item, i) => (Name: $"item{i + 1}", item)).ToArray();
            ReadValues(method, items);

            method.AddEmptyLine();
            method.Add($"return {definition.GetConstructor(string.Join(", ", items.Select(item => item.Name)))};");

            AddMethod(method);
        }

        private void AddReadMethod(UnionDefinition definition, int id)
        {
            // See bookmark 628227999 for all places where a union is serialized/deserialized.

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

            method.Add("_ => throw new global::Bon.Serializer.DeserializationFailedException($\"Unknown union ID {id}.\"),");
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
