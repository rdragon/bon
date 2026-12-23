namespace Bon.SourceGeneration
{
    readonly struct ContextClass
    {
        public string NamespaceName { get; }

        public string ClassName { get; }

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
