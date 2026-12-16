using Lunaria.Proto.Generator;

if (args.Length == 0 || args.Contains("--help", StringComparer.Ordinal))
{
    Console.WriteLine("Usage: dotnet run --project Protocol/Lunaria.Proto.Generator -- <schema-directory> [--protoc <executable>] [--output <directory>]");
    return;
}

try
{
    var options = GeneratorOptions.Parse(args);
    var generator = new ProtocolGenerator(options);
    generator.Generate();
}
catch (Exception exception) when (exception is ArgumentException or IOException or InvalidOperationException or System.ComponentModel.Win32Exception)
{
    Console.Error.WriteLine(exception.Message);
    Environment.ExitCode = 1;
}
