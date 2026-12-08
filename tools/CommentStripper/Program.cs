using System.Text;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

foreach (var path in args)
{
    var text = File.ReadAllText(path);
    var tree = CSharpSyntaxTree.ParseText(text, new CSharpParseOptions(LanguageVersion.Preview));
    var root = tree.GetRoot();
    var newRoot = new Stripper().Visit(root);
    var result = newRoot.ToFullString();
    result = Regex.Replace(result, @"[ \t]+(\r?\n)", "$1");
    result = Regex.Replace(result, @"(\r?\n){3,}", "\r\n\r\n");
    result = Regex.Replace(result, @"(\{\r?\n)(\r?\n)+", "$1");
    result = Regex.Replace(result, @"(\r?\n)(\r?\n)+(\s*\})", "$1$3");
    result = result.TrimStart('\r', '\n');
    File.WriteAllText(path, result, new UTF8Encoding(true));
    Console.WriteLine($"{path}: {text.Length} -> {result.Length}");
}

class Stripper : CSharpSyntaxRewriter
{
    public Stripper() : base(true) { }
    static bool IsComment(SyntaxTrivia t) => t.IsKind(SyntaxKind.SingleLineCommentTrivia) || t.IsKind(SyntaxKind.MultiLineCommentTrivia)
        || t.IsKind(SyntaxKind.SingleLineDocumentationCommentTrivia) || t.IsKind(SyntaxKind.MultiLineDocumentationCommentTrivia);
    static bool IsDoc(SyntaxTrivia t) => t.IsKind(SyntaxKind.SingleLineDocumentationCommentTrivia) || t.IsKind(SyntaxKind.MultiLineDocumentationCommentTrivia);

    static SyntaxTriviaList Clean(SyntaxTriviaList list, bool leading)
    {
        var outp = new List<SyntaxTrivia>();
        for (int i = 0; i < list.Count; i++)
        {
            var t = list[i];
            if (!IsComment(t)) { outp.Add(t); continue; }
            while (outp.Count > 0 && outp[^1].IsKind(SyntaxKind.WhitespaceTrivia)) outp.RemoveAt(outp.Count - 1);
            bool lineStart = outp.Count == 0 || outp[^1].IsKind(SyntaxKind.EndOfLineTrivia);
            if (IsDoc(t)) continue;
            if (leading && lineStart && i + 1 < list.Count && list[i + 1].IsKind(SyntaxKind.EndOfLineTrivia)) i++;
        }
        return SyntaxFactory.TriviaList(outp);
    }

    public override SyntaxToken VisitToken(SyntaxToken token)
    {
        token = base.VisitToken(token);
        return token.WithLeadingTrivia(Clean(token.LeadingTrivia, true)).WithTrailingTrivia(Clean(token.TrailingTrivia, false));
    }
}
