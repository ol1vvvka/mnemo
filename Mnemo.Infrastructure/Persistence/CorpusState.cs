namespace Mnemo.Infrastructure.Persistence;

public sealed class CorpusState
{
    public const int SingletonId = 1;

    private CorpusState() { }

    public int Id { get; private set; }
    public long Revision { get; private set; }
    public int IndexVersion { get; private set; }

    public void Advance() => Revision = checked(Revision + 1);

    public void MarkIndex(int version)
    {
        IndexVersion = version;
        Advance();
    }
}
