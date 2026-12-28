namespace Mnemo.Application.Documents;

public interface IDocumentParser
{
    ParsedMarkdown Parse(string markdown);
}
