namespace Mnemo.Domain.Documents;

public sealed class Category
{
    private Category() { }

    public Category(Guid id, string name, string normalizedName)
    {
        if (id == Guid.Empty)
            throw new ArgumentException("Идентификатор категории не задан.", nameof(id));
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(normalizedName);

        Id = id;
        Name = name;
        NormalizedName = normalizedName;
    }

    public Guid Id { get; private set; }
    public string Name { get; private set; } = null!;
    public string NormalizedName { get; private set; } = null!;
}
