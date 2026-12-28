using Microsoft.EntityFrameworkCore;
using Mnemo.Domain.Documents;
using NpgsqlTypes;

namespace Mnemo.Infrastructure.Persistence;

public sealed class MnemoDbContext(DbContextOptions<MnemoDbContext> options) : DbContext(options)
{
    public DbSet<Document> Documents => Set<Document>();
    public DbSet<DocumentVersion> Versions => Set<DocumentVersion>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Tag> Tags => Set<Tag>();
    public DbSet<VersionTag> VersionTags => Set<VersionTag>();
    public DbSet<CorpusState> CorpusStates => Set<CorpusState>();
    public DbSet<SearchDocumentIndex> SearchIndexes => Set<SearchDocumentIndex>();
    public DbSet<SearchTerm> SearchTerms => Set<SearchTerm>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        var documents = model.Entity<Document>();
        documents.ToTable("documents");
        documents.HasKey(d => d.Id);
        documents.Property(d => d.Id).ValueGeneratedNever();
        documents.Property(d => d.CurrentVersionId).IsConcurrencyToken();
        documents.HasIndex(d => d.UpdatedAt);
        documents.HasOne<DocumentVersion>().WithMany()
            .HasForeignKey(d => new { d.Id, d.CurrentVersionId })
            .HasPrincipalKey(v => new { v.DocumentId, v.Id })
            .OnDelete(DeleteBehavior.NoAction);

        var versions = model.Entity<DocumentVersion>();
        versions.ToTable("document_versions");
        versions.HasKey(v => v.Id);
        versions.Property(v => v.Id).ValueGeneratedNever();
        versions.HasIndex(v => new { v.DocumentId, v.Number }).IsUnique();
        versions.Property(v => v.Title).HasMaxLength(200);
        versions.Property(v => v.Author).HasMaxLength(100);
        versions.HasOne<Document>().WithMany()
            .HasForeignKey(v => v.DocumentId).OnDelete(DeleteBehavior.Cascade);
        versions.HasOne<Category>().WithMany()
            .HasForeignKey(v => v.CategoryId).OnDelete(DeleteBehavior.Restrict);
        versions.HasMany(v => v.Tags).WithOne()
            .HasForeignKey(t => t.VersionId).OnDelete(DeleteBehavior.Cascade);
        versions.Navigation(v => v.Tags).UsePropertyAccessMode(PropertyAccessMode.Field);

        var categories = model.Entity<Category>();
        categories.ToTable("categories");
        categories.HasKey(c => c.Id);
        categories.Property(c => c.Id).ValueGeneratedNever();
        categories.Property(c => c.Name).HasMaxLength(100);
        categories.Property(c => c.NormalizedName).HasMaxLength(100);
        categories.HasIndex(c => c.NormalizedName).IsUnique();

        var tags = model.Entity<Tag>();
        tags.ToTable("tags");
        tags.HasKey(t => t.Id);
        tags.Property(t => t.Id).ValueGeneratedNever();
        tags.Property(t => t.Name).HasMaxLength(100);
        tags.Property(t => t.NormalizedName).HasMaxLength(100);
        tags.HasIndex(t => t.NormalizedName).IsUnique();

        var versionTags = model.Entity<VersionTag>();
        versionTags.ToTable("version_tags");
        versionTags.HasKey(t => new { t.VersionId, t.TagId });
        versionTags.HasOne<Tag>().WithMany()
            .HasForeignKey(t => t.TagId).OnDelete(DeleteBehavior.Restrict);

        var corpus = model.Entity<CorpusState>();
        corpus.ToTable("corpus_state");
        corpus.HasKey(s => s.Id);
        corpus.Property(s => s.Id).ValueGeneratedNever();
        corpus.HasData(new { Id = CorpusState.SingletonId, Revision = 0L, IndexVersion = 0 });

        var search = model.Entity<SearchDocumentIndex>();
        search.ToTable("search_indexes");
        search.HasKey(i => i.VersionId);
        search.Property(i => i.VersionId).ValueGeneratedNever();
        search.HasOne<DocumentVersion>().WithOne()
            .HasForeignKey<SearchDocumentIndex>(i => i.VersionId).OnDelete(DeleteBehavior.Cascade);
        search.Property<NpgsqlTsVector>("SearchVector").HasComputedColumnSql("array_to_tsvector(\"Lexemes\")", stored: true);
        search.HasIndex("SearchVector").HasMethod("GIN");

        var terms = model.Entity<SearchTerm>();
        terms.ToTable("search_terms");
        terms.HasKey(t => new { t.VersionId, t.Term });
        terms.Property(t => t.Term).HasMaxLength(64);
        terms.HasIndex(t => t.Term);
        terms.HasOne<SearchDocumentIndex>().WithMany()
            .HasForeignKey(t => t.VersionId).OnDelete(DeleteBehavior.Cascade);
    }
}
