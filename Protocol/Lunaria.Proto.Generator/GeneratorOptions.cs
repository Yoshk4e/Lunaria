namespace Lunaria.Proto.Generator;

internal sealed record GeneratorOptions(string Source, string Output, string Protoc)
{
    public static GeneratorOptions Parse(string[] args)
    {
        var source = Path.GetFullPath(args[0]);
        var output = Path.GetFullPath("Protocol/Lunaria.Proto/Generated");
        var protoc = Environment.GetEnvironmentVariable("PROTOC") ?? "protoc";
        for (var index = 1; index < args.Length; index += 2)
        {
            if (index + 1 == args.Length)
                throw new ArgumentException($"Missing value for {args[index]}");
            switch (args[index])
            {
                case "--protoc":
                    protoc = args[index + 1];
                    break;
                case "--output":
                    output = Path.GetFullPath(args[index + 1]);
                    break;
                default:
                    throw new ArgumentException($"Unknown option {args[index]}");
            }
        }
        if (!Directory.Exists(source))
            throw new ArgumentException($"Schema directory does not exist: {source}");
        return new GeneratorOptions(source, output, protoc);
    }
}
