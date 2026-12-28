using Bon.SourceGeneration.Definitions;
using System;
using System.Collections.Generic;

namespace Bon.SourceGeneration.CodeGenerators
{
    /// <summary>
    /// Generates code for consecutive values, such as the members of a record.
    /// If multiple values in a row always take up the same number of bytes, then the bytes of these values are taken from the reader or
    /// writer all at once, which is faster than handling the values one by one.
    /// </summary>
    internal static class FixedWidth
    {
        /// <summary>
        /// The same as BonReader.MaxTakeCount.
        /// </summary>
        private const int MaxTakeCount = 256;

        /// <param name="values">The name and definition of each value.</param>
        /// <param name="source">The reader or writer.</param>
        /// <param name="handleValue">Returns the code for a single value.</param>
        /// <param name="handleBytes">Returns the code for a value, given the bytes to read the value from or to write the value to.</param>
        public static IEnumerable<string> HandleValues(
            IReadOnlyList<(string Name, IDefinition Definition)> values,
            string source,
            Func<string, IDefinition, string> handleValue,
            Func<string, IDefinition, string, string> handleBytes)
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
                    yield return handleValue(values[i].Name, values[i].Definition);
                    i++;
                    continue;
                }

                var bytes = $"bytes{i}";
                yield return $"var {bytes} = {source}.Take({totalWidth});";

                for (var offset = 0; i < end; i++)
                {
                    var (name, definition) = values[i];
                    yield return handleBytes(name, definition, $"{bytes}.Slice({offset})");
                    offset += GetFixedWidth(definition).Value;
                }
            }
        }

        /// <summary>
        /// Whether this is a number or enum that has the same bytes in a message as in memory.
        /// An array or list of these values can be read and written all at once.
        /// </summary>
        public static bool IsNumber(IDefinition definition)
        {
            switch (definition)
            {
                case NativeDefinition native: return native.IsFixedWidthNumber;
                case EnumDefinition enumDefinition: return IsNumber(enumDefinition.UnderlyingDefinition);
                default: return false;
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
    }
}
