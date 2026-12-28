using System;
using Microsoft.EntityFrameworkCore.Migrations;
using NpgsqlTypes;

#nullable disable

namespace Mnemo.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SearchIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "IndexVersion",
                table: "corpus_state",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "search_indexes",
                columns: table => new
                {
                    VersionId = table.Column<Guid>(type: "uuid", nullable: false),
                    TokenCount = table.Column<int>(type: "integer", nullable: false),
                    Lexemes = table.Column<string[]>(type: "text[]", nullable: false),
                    SearchVector = table.Column<NpgsqlTsVector>(type: "tsvector", nullable: true, computedColumnSql: "array_to_tsvector(\"Lexemes\")", stored: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_search_indexes", x => x.VersionId);
                    table.ForeignKey(
                        name: "FK_search_indexes_document_versions_VersionId",
                        column: x => x.VersionId,
                        principalTable: "document_versions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "search_terms",
                columns: table => new
                {
                    VersionId = table.Column<Guid>(type: "uuid", nullable: false),
                    Term = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Frequency = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_search_terms", x => new { x.VersionId, x.Term });
                    table.ForeignKey(
                        name: "FK_search_terms_search_indexes_VersionId",
                        column: x => x.VersionId,
                        principalTable: "search_indexes",
                        principalColumn: "VersionId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.UpdateData(
                table: "corpus_state",
                keyColumn: "Id",
                keyValue: 1,
                column: "IndexVersion",
                value: 0);

            migrationBuilder.CreateIndex(
                name: "IX_search_indexes_SearchVector",
                table: "search_indexes",
                column: "SearchVector")
                .Annotation("Npgsql:IndexMethod", "GIN");

            migrationBuilder.CreateIndex(
                name: "IX_search_terms_Term",
                table: "search_terms",
                column: "Term");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "search_terms");

            migrationBuilder.DropTable(
                name: "search_indexes");

            migrationBuilder.DropColumn(
                name: "IndexVersion",
                table: "corpus_state");
        }
    }
}
