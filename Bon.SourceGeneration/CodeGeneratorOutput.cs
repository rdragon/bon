namespace Bon.SourceGeneration
{
    internal readonly struct CodeGeneratorOutput
    {
        public string Code { get; }

        public string FileName { get; }

        public CodeGeneratorOutput(string code, string fileName)
        {
            Code = code;
            FileName = fileName;
        }
    }
}
