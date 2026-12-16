using System.Diagnostics;
using System.Text;
using Google.Protobuf.Reflection;

namespace Lunaria.Proto.Generator;

internal sealed class ProtocolGenerator(GeneratorOptions options)
{
    public void Generate()
    {
        var files = Directory.GetFiles(options.Source, "*.proto", SearchOption.AllDirectories)
            .Order(StringComparer.Ordinal).ToArray();
        if (files.Length == 0)
            throw new InvalidOperationException("No protocol schemas found");

        var temporary = Directory.CreateTempSubdirectory("lunaria-proto-");
        try
        {
            var generated = Path.Combine(temporary.FullName, "Messages");
            Directory.CreateDirectory(generated);
            var descriptorPath = Path.Combine(temporary.FullName, "schemas.pb");
            Compile(files, generated, descriptorPath);
            using var descriptors = File.OpenRead(descriptorPath);
            var schemas = FileDescriptorSet.Parser.ParseFrom(descriptors);
            var names = new MessageNames(schemas);
            var commands = new CommandBindings(schemas, names).Generate();
            var messages = Directory.GetFiles(generated, "*.cs").ToDictionary(
                file => Path.GetFileName(file), file => names.Rewrite(File.ReadAllText(file)), StringComparer.Ordinal);
            WriteFiles(Path.Combine(options.Output, "Messages"), messages);
            WriteFiles(Path.Combine(options.Output, "Cmds"), commands);
            Console.WriteLine($"Generated {messages.Count} message files and {commands.Count} command-binding files");
        }
        finally
        {
            foreach (var file in Directory.GetFiles(temporary.FullName, "*", SearchOption.AllDirectories))
                File.Delete(file);
            Directory.Delete(Path.Combine(temporary.FullName, "Messages"));
            Directory.Delete(temporary.FullName);
        }
    }

    private void Compile(string[] files, string output, string descriptors)
    {
        var start = new ProcessStartInfo(options.Protoc) { UseShellExecute = false };
        foreach (var directory in files.Select(Path.GetDirectoryName).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal))
            start.ArgumentList.Add("--proto_path=" + directory);
        start.ArgumentList.Add("--csharp_out=" + output);
        start.ArgumentList.Add("--descriptor_set_out=" + descriptors);
        start.ArgumentList.Add("--include_source_info");
        foreach (var file in files)
            start.ArgumentList.Add(file);
        using var process = Process.Start(start) ?? throw new InvalidOperationException("Could not start protoc");
        process.WaitForExit();
        if (process.ExitCode != 0)
            throw new InvalidOperationException($"protoc exited with code {process.ExitCode}");
    }

    private static void WriteFiles(string directory, Dictionary<string, string> files)
    {
        Directory.CreateDirectory(directory);
        foreach (var existing in Directory.GetFiles(directory, "*.cs"))
        {
            if (!files.ContainsKey(Path.GetFileName(existing)))
                File.Delete(existing);
        }
        foreach (var (name, content) in files)
            File.WriteAllText(Path.Combine(directory, name), content, new UTF8Encoding(false));
    }
}
