using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Trackwise.Infrastructure.Persistence.Migrations.Tenant
{
    /// <inheritdoc />
    public partial class RenameMarkupTypeFlatToFixedAmount : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // 1. Backfill empty string defaults introduced by AddCarrierAndTariffDirectionSync
            migrationBuilder.Sql(@"
                UPDATE tariff_rates
                SET markup_type = 'None'
                WHERE markup_type = '';
            ");

            // (Optional) If tariffs already had rows before direction was added with defaultValue: "",
            // set a valid TariffDirection enum string here too (e.g., 'Export', 'Import', or 'Both'):
            // migrationBuilder.Sql("UPDATE tariffs SET direction = 'Both' WHERE direction = '';");

            // 2. Automatically replace 'Flat' -> 'FixedAmount' across any markup_type column in the schema
            migrationBuilder.Sql(@"
                DO $$
                DECLARE
                    r RECORD;
                BEGIN
                    FOR r IN
                        SELECT table_schema, table_name, column_name
                        FROM information_schema.columns
                        WHERE column_name = 'markup_type'
                          AND data_type IN ('text', 'character varying')
                          AND table_schema = current_schema()
                    LOOP
                        EXECUTE format(
                            'UPDATE %I.%I SET %I = ''FixedAmount'' WHERE %I = ''Flat''',
                            r.table_schema, r.table_name, r.column_name, r.column_name
                        );
                    END LOOP;
                END $$;
            ");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
                DO $$
                DECLARE
                    r RECORD;
                BEGIN
                    FOR r IN
                        SELECT table_schema, table_name, column_name
                        FROM information_schema.columns
                        WHERE column_name = 'markup_type'
                          AND data_type IN ('text', 'character varying')
                          AND table_schema = current_schema()
                    LOOP
                        EXECUTE format(
                            'UPDATE %I.%I SET %I = ''Flat'' WHERE %I = ''FixedAmount''',
                            r.table_schema, r.table_name, r.column_name, r.column_name
                        );
                    END LOOP;
                END $$;
            ");
        }
    }
}
