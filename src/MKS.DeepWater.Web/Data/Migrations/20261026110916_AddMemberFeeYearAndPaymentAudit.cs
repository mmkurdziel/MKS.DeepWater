using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MKS.DeepWater.Web.Data.Migrations
{
    /// <summary>
    /// Wymiar składki na członka i rok, liczba osób zamiast liczby udziałów oraz audyt
    /// i miękkie usuwanie na wpłatach.
    /// <para>
    /// <b>Kolejność kroków jest istotna.</b> Wersja wygenerowana automatycznie usuwała
    /// <c>SharesCount</c> przed dodaniem <c>PersonCount</c> (czyli gubiła liczby osób)
    /// i zakładała klucz obcy z wpłat na wymiar roku, nie zakładając wcześniej samych
    /// wymiarów (czyli padała na każdej istniejącej wpłacie). Oba kroki są tu przestawione
    /// i uzupełnione przeniesieniem danych.
    /// </para>
    /// </summary>
    public partial class AddMemberFeeYearAndPaymentAudit : Migration
    {
        /// <summary>
        /// Format, w jakim EF Core zapisuje <see cref="DateTimeOffset"/> na SQLite.
        /// Wartości wstawiane surowym SQL-em muszą go trzymać, inaczej odczyt się wywali.
        /// </summary>
        private const string UtcNowSql = "strftime('%Y-%m-%d %H:%M:%S', 'now') || '.0000000+00:00'";

        /// <summary>Autor rekordów powstałych w tej migracji - widoczny w audycie.</summary>
        private const string MigrationActor = "system:migracja";

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // --- Stawka: za udział -> za osobę (sama zmiana nazwy, wartości zostają) ---

            migrationBuilder.RenameColumn(
                name: "AmountPerShare",
                table: "FeeRates",
                newName: "AmountPerPerson");

            // --- Członek: liczba udziałów -> liczba osób, plus autorzy zmian ---

            migrationBuilder.AddColumn<double>(
                name: "PersonCount",
                table: "Members",
                type: "REAL",
                nullable: false,
                defaultValue: 1.0);

            migrationBuilder.AddColumn<string>(
                name: "CreatedBy",
                table: "Members",
                type: "TEXT",
                maxLength: 256,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "UpdatedBy",
                table: "Members",
                type: "TEXT",
                maxLength: 256,
                nullable: true);

            // Przeniesienie wartości MUSI wyprzedzić usunięcie kolumny źródłowej.
            migrationBuilder.Sql(@"UPDATE ""Members"" SET ""PersonCount"" = ""SharesCount"";");

            migrationBuilder.DropColumn(
                name: "SharesCount",
                table: "Members");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Members_PersonCount",
                table: "Members",
                sql: "\"PersonCount\" >= 0");

            // --- Wpłata: audyt, miękkie usuwanie, deklaracja wpłacającego, ślad importu ---

            migrationBuilder.AddColumn<double>(
                name: "DeclaredPersonCount",
                table: "FeePayments",
                type: "REAL",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CreatedBy",
                table: "FeePayments",
                type: "TEXT",
                maxLength: 256,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "UpdatedAt",
                table: "FeePayments",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "UpdatedBy",
                table: "FeePayments",
                type: "TEXT",
                maxLength: 256,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "DeletedAt",
                table: "FeePayments",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DeletedBy",
                table: "FeePayments",
                type: "TEXT",
                maxLength: 256,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Source",
                table: "FeePayments",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ImportedAt",
                table: "FeePayments",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "BankOperationDate",
                table: "FeePayments",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "BankBookingDate",
                table: "FeePayments",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CounterpartyName",
                table: "FeePayments",
                type: "TEXT",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CounterpartyAccount",
                table: "FeePayments",
                type: "TEXT",
                maxLength: 34,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "BankTitle",
                table: "FeePayments",
                type: "TEXT",
                maxLength: 160,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "BankRowHash",
                table: "FeePayments",
                type: "TEXT",
                maxLength: 64,
                nullable: true);

            // --- Wymiar składki: członek + rok ---

            migrationBuilder.CreateTable(
                name: "MemberFeeYears",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    MemberId = table.Column<int>(type: "INTEGER", nullable: false),
                    Year = table.Column<int>(type: "INTEGER", nullable: false),
                    PersonCount = table.Column<double>(type: "REAL", nullable: false),
                    BaseFeeAmount = table.Column<double>(type: "REAL", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                    CreatedBy = table.Column<string>(type: "TEXT", maxLength: 256, nullable: true),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: true),
                    UpdatedBy = table.Column<string>(type: "TEXT", maxLength: 256, nullable: true),
                    DeletedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: true),
                    DeletedBy = table.Column<string>(type: "TEXT", maxLength: 256, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MemberFeeYears", x => x.Id);
                    table.UniqueConstraint("AK_MemberFeeYears_MemberId_Year", x => new { x.MemberId, x.Year });
                    table.CheckConstraint("CK_MemberFeeYears_BaseFeeAmount", "\"BaseFeeAmount\" >= 0");
                    table.CheckConstraint("CK_MemberFeeYears_PersonCount", "\"PersonCount\" >= 0");
                    table.ForeignKey(
                        name: "FK_MemberFeeYears_Members_MemberId",
                        column: x => x.MemberId,
                        principalTable: "Members",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_MemberFeeYears_Year",
                table: "MemberFeeYears",
                column: "Year");

            migrationBuilder.CreateIndex(
                name: "IX_MemberFeeYears_DeletedAt",
                table: "MemberFeeYears",
                column: "DeletedAt");

            migrationBuilder.CreateIndex(
                name: "IX_FeePayments_DeletedAt",
                table: "FeePayments",
                column: "DeletedAt");

            migrationBuilder.CreateIndex(
                name: "IX_FeePayments_BankRowHash",
                table: "FeePayments",
                column: "BankRowHash",
                unique: true,
                filter: "\"BankRowHash\" IS NOT NULL");

            // Wymiar dla każdej pary (członek, rok), która już ma wpłaty. MUSI wyprzedzić
            // klucz obcy - bez tego AddForeignKey przewraca się na pierwszej istniejącej
            // wpłacie. Liczba osób z karty członka (przeniesiona wyżej z udziałów), stawka
            // z uchwały na dany rok, a gdy dla tego roku stawki nie ma - 180 zł, stawka
            // obowiązująca w latach, z których pochodzą dotychczasowe dane.
            // Usunięci miękko członkowie też dostają wymiar: ich wpłaty zostają w bazie
            // i również potrzebują celu dla klucza obcego.
            migrationBuilder.Sql($@"
                INSERT INTO ""MemberFeeYears""
                    (""MemberId"", ""Year"", ""PersonCount"", ""BaseFeeAmount"", ""CreatedAt"", ""CreatedBy"")
                SELECT
                    p.""MemberId"",
                    p.""FeeYear"",
                    m.""PersonCount"",
                    COALESCE((SELECT r.""AmountPerPerson"" FROM ""FeeRates"" r
                              WHERE r.""Year"" = p.""FeeYear""), 180.0),
                    {UtcNowSql},
                    '{MigrationActor}'
                FROM (SELECT DISTINCT ""MemberId"", ""FeeYear"" FROM ""FeePayments"") p
                JOIN ""Members"" m ON m.""Id"" = p.""MemberId"";");

            migrationBuilder.AddForeignKey(
                name: "FK_FeePayments_MemberFeeYears_MemberId_FeeYear",
                table: "FeePayments",
                columns: new[] { "MemberId", "FeeYear" },
                principalTable: "MemberFeeYears",
                principalColumns: new[] { "MemberId", "Year" },
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_FeePayments_MemberFeeYears_MemberId_FeeYear",
                table: "FeePayments");

            migrationBuilder.DropTable(
                name: "MemberFeeYears");

            migrationBuilder.DropIndex(
                name: "IX_FeePayments_BankRowHash",
                table: "FeePayments");

            migrationBuilder.DropIndex(
                name: "IX_FeePayments_DeletedAt",
                table: "FeePayments");

            foreach (var column in new[]
                     {
                         "DeclaredPersonCount", "CreatedBy", "UpdatedAt", "UpdatedBy",
                         "DeletedAt", "DeletedBy", "Source", "ImportedAt",
                         "BankOperationDate", "BankBookingDate", "CounterpartyName",
                         "CounterpartyAccount", "BankTitle", "BankRowHash"
                     })
            {
                migrationBuilder.DropColumn(name: column, table: "FeePayments");
            }

            migrationBuilder.DropCheckConstraint(
                name: "CK_Members_PersonCount",
                table: "Members");

            // Kolumna docelowa powstaje przed usunięciem źródłowej - inaczej wycofanie
            // migracji gubiłoby liczby osób tak samo, jak jej nałożenie w wersji
            // wygenerowanej automatycznie.
            migrationBuilder.AddColumn<int>(
                name: "SharesCount",
                table: "Members",
                type: "INTEGER",
                nullable: false,
                defaultValue: 1);

            // Zaokrąglenie w górę: liczba osób jest ułamkowa, udziały były całkowite.
            // Gospodarstwo rozliczane za 2,5 osoby wraca jako 3 udziały, nie 2 - zaniżenie
            // byłoby gorsze od zawyżenia.
            migrationBuilder.Sql(
                @"UPDATE ""Members"" SET ""SharesCount"" = CAST(""PersonCount"" + 0.9999 AS INTEGER);");

            migrationBuilder.DropColumn(
                name: "PersonCount",
                table: "Members");

            migrationBuilder.DropColumn(
                name: "CreatedBy",
                table: "Members");

            migrationBuilder.DropColumn(
                name: "UpdatedBy",
                table: "Members");

            migrationBuilder.RenameColumn(
                name: "AmountPerPerson",
                table: "FeeRates",
                newName: "AmountPerShare");
        }
    }
}
