using Google.Protobuf.Reflection;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Lunaria.Proto.Generator;

internal sealed class MessageNames : CSharpSyntaxRewriter
{
    private readonly Dictionary<string, string> _names;

    public MessageNames(FileDescriptorSet schemas)
    {
        _names = schemas.File.SelectMany(file => MessageTypes(file.MessageType))
            .Select(message => message.Name).Where(name => name.Contains('_'))
            .Distinct(StringComparer.Ordinal)
            .ToDictionary(name => name, name => name.Replace("_", "", StringComparison.Ordinal), StringComparer.Ordinal);
        var collision = _names.GroupBy(pair => pair.Value).FirstOrDefault(group => group.Count() > 1);
        if (collision is not null)
            throw new InvalidOperationException($"C# message name collision: {collision.Key}");
    }

    public string NameOf(string name) => _names.GetValueOrDefault(name, name);

    public string Rewrite(string source)
    {
        var tree = CSharpSyntaxTree.ParseText(source);
        return Visit(tree.GetRoot())!.ToFullString();
    }

    public override SyntaxToken VisitToken(SyntaxToken token)
    {
        // Rename C# identifiers only, retain original protobuf names in descriptor data and strings.
        if (token.IsKind(SyntaxKind.IdentifierToken) && _names.TryGetValue(token.ValueText, out var name))
            return SyntaxFactory.Identifier(token.LeadingTrivia, name, token.TrailingTrivia);
        return base.VisitToken(token);
    }

    private static IEnumerable<DescriptorProto> MessageTypes(IEnumerable<DescriptorProto> messages)
    {
        foreach (var message in messages)
        {
            yield return message;
            foreach (var nested in MessageTypes(message.NestedType))
                yield return nested;
        }
    }
}
