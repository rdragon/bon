using Microsoft.CodeAnalysis;
using System;
using System.Runtime.Serialization;

namespace Bon.SourceGeneration
{
    [Serializable]
    public sealed class SourceGenerationException : Exception
    {
        public Diagnostic Diagnostic { get; }

        /// <summary>
        /// The type or member at which the error is reported. This can change, see <see cref="ShouldMoveTo"/>.
        /// </summary>
        private readonly ISymbol _symbol;

        public SourceGenerationException(string message) : base(message) { }

        public SourceGenerationException(Diagnostic diagnostic) : base(diagnostic.GetMessage())
        {
            Diagnostic = diagnostic;
        }

        public SourceGenerationException(string message, int number, ISymbol symbol) :
            this(DiagnosticHelper.GetError(number, message, symbol))
        {
            _symbol = symbol;
        }

        /// <summary>
        /// Reports the error at the location of the provided type or member.
        /// </summary>
        public SourceGenerationException(SourceGenerationException exception, ISymbol newLocation) :
            this(Diagnostic.Create(exception.Diagnostic.Descriptor, newLocation.TryGetLocation()))
        {
            _symbol = newLocation;
        }

        /// <summary>
        /// Whether to report the error at the provided type, or at a member that it declares.
        /// This is done if the error has no location in the source code of the project, for example because it is an error in the class Uri.
        /// However, if that class is a type argument, as in Node&lt;Uri&gt;, then the code that uses Node&lt;Uri&gt; is wrong and not Node.
        /// </summary>
        /// <param name="compilation">
        /// The compilation of the project. In an IDE the types of other projects also have source code, but no error can be reported there.
        /// </param>
        public bool ShouldMoveTo(ITypeSymbol type, Compilation compilation)
        {
            var tree = Diagnostic.Location.SourceTree;

            // If Node<T> has a member of type Uri that does not depend on T, then for Node<Uri> the error is still reported at the code that
            // uses Node<Uri>. This is accepted, because it is rare and the message names the wrong type.
            return (tree is null || !compilation.ContainsSyntaxTree(tree)) && !type.Contains(_symbol);
        }

        private SourceGenerationException(SerializationInfo info, StreamingContext context) : base(info, context) { }
    }
}
