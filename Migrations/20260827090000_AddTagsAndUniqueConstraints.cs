using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DarMirFurniture.Migrations
{
    /// <summary>
    /// Adds the explicit Many-to-Many relationship between products and tags
    /// (Tags + ProductTags junction table) and the database level uniqueness
    /// guarantees required by the domain rules:
    /// <list type="bullet">
    ///   <item><description>Orders.OrderNumber is unique.</description></item>
    ///   <item><description>A customer can review a product only once.</description></item>
    ///   <item><description>Tag names are unique.</description></item>
    /// </list>
    /// Existing duplicated data is normalised before the unique indexes are
    /// created so the migration also succeeds on a database that already holds
    /// records.
    /// </summary>
    public partial class AddTagsAndUniqueConstraints : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // ---------------------------------------------------------------
            // Many-to-Many: Product <-> Tag (explicit junction entity)
            // ---------------------------------------------------------------
            migrationBuilder.CreateTable(
                name: "Tags",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Name = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<System.DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Tags", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ProductTags",
                columns: table => new
                {
                    ProductId = table.Column<int>(type: "int", nullable: false),
                    TagId = table.Column<int>(type: "int", nullable: false),
                    AssignedAt = table.Column<System.DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    // Composite primary key: the same tag can never be linked
                    // twice to the same product.
                    table.PrimaryKey("PK_ProductTags", x => new { x.ProductId, x.TagId });
                    table.ForeignKey(
                        name: "FK_ProductTags_Products_ProductId",
                        column: x => x.ProductId,
                        principalTable: "Products",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ProductTags_Tags_TagId",
                        column: x => x.TagId,
                        principalTable: "Tags",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ProductTags_TagId",
                table: "ProductTags",
                column: "TagId");

            migrationBuilder.CreateIndex(
                name: "IX_Tags_Name",
                table: "Tags",
                column: "Name",
                unique: true);

            // ---------------------------------------------------------------
            // Normalise existing data before enforcing uniqueness.
            // ---------------------------------------------------------------

            // Keep only the newest review per (product, customer) pair.
            migrationBuilder.Sql(@"
WITH Duplicates AS (
    SELECT Id,
           ROW_NUMBER() OVER (PARTITION BY ProductId, UserId ORDER BY CreatedAt DESC, Id DESC) AS RowNo
    FROM Reviews
)
DELETE FROM Reviews
WHERE Id IN (SELECT Id FROM Duplicates WHERE RowNo > 1);");

            // Re-number any duplicated order number using the primary key,
            // which is unique by definition.
            migrationBuilder.Sql(@"
WITH Duplicates AS (
    SELECT Id,
           ROW_NUMBER() OVER (PARTITION BY OrderNumber ORDER BY Id) AS RowNo
    FROM Orders
)
UPDATE Orders
SET OrderNumber = CONCAT('DM', RIGHT(CONCAT('00000000', CONVERT(varchar(20), Id)), 8))
WHERE Id IN (SELECT Id FROM Duplicates WHERE RowNo > 1);");

            // ---------------------------------------------------------------
            // Uniqueness constraints
            // ---------------------------------------------------------------

            // The composite unique index starts with ProductId, therefore it
            // also serves the ProductId foreign key and the old single column
            // index is no longer needed.
            migrationBuilder.DropIndex(
                name: "IX_Reviews_ProductId",
                table: "Reviews");

            migrationBuilder.CreateIndex(
                name: "IX_Reviews_ProductId_UserId",
                table: "Reviews",
                columns: new[] { "ProductId", "UserId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Orders_OrderNumber",
                table: "Orders",
                column: "OrderNumber",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Orders_OrderNumber",
                table: "Orders");

            migrationBuilder.DropIndex(
                name: "IX_Reviews_ProductId_UserId",
                table: "Reviews");

            migrationBuilder.CreateIndex(
                name: "IX_Reviews_ProductId",
                table: "Reviews",
                column: "ProductId");

            migrationBuilder.DropTable(
                name: "ProductTags");

            migrationBuilder.DropTable(
                name: "Tags");
        }
    }
}