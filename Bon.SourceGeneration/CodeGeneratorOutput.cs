namespace Bon.SourceGeneration
{
    internal readonly struct CodeGeneratorOutput
    {
        public string Code { get; }

        public string FileName { get; }

        public string DebugOutputDirectory { get; }

        public CodeGeneratorOutput(string code, string fileName, string debugOutputDirectory)
        {
            Code = code;
            FileName = fileName;
            DebugOutputDirectory = debugOutputDirectory;
        }
    }
}
