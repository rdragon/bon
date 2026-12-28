namespace Bon.SourceGeneration
{
    readonly struct ContextClass
    {
        /// <summary>
        /// Null if the class is in the global namespace.
        /// </summary>
        public string NamespaceName { get; }

        public string ClassName { get; }

        /// <summary>
        /// The name of the file with the generated code. Contains the namespace, because the name has to be unique within the project.
        /// The @ of a namespace that is a keyword is not allowed in the name.
        /// </summary>
        public string FileName => (NamespaceName is null ? "" : NamespaceName.Replace("@", "") + ".") + ClassName + ".g.cs";

        /// <summary>
        /// Whether the class is a record class.
        /// </summary>
        public bool IsRecord { get; }

        public string DebugOutputDirectory { get; }

        public ContextClass(string namespaceName, string className, bool isRecord, string debugOutputDirectory)
        {
            NamespaceName = namespaceName;
            ClassName = className;
            IsRecord = isRecord;
            DebugOutputDirectory = debugOutputDirectory;
        }
    }
}
