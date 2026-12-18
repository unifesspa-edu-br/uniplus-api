using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class DeclaraACoberturaDoCalendario : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateOnly>(
                name: "fim_da_cobertura",
                schema: "configuracao",
                table: "calendarios_de_dias_uteis",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "inicio_da_cobertura",
                schema: "configuracao",
                table: "calendarios_de_dias_uteis",
                type: "date",
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_calendarios_de_dias_uteis_cobertura_completa_e_ordenada",
                schema: "configuracao",
                table: "calendarios_de_dias_uteis",
                sql: "(inicio_da_cobertura IS NULL AND fim_da_cobertura IS NULL) OR (inicio_da_cobertura IS NOT NULL AND fim_da_cobertura IS NOT NULL AND inicio_da_cobertura <= fim_da_cobertura)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_calendarios_de_dias_uteis_cobertura_completa_e_ordenada",
                schema: "configuracao",
                table: "calendarios_de_dias_uteis");

            migrationBuilder.DropColumn(
                name: "fim_da_cobertura",
                schema: "configuracao",
                table: "calendarios_de_dias_uteis");

            migrationBuilder.DropColumn(
                name: "inicio_da_cobertura",
                schema: "configuracao",
                table: "calendarios_de_dias_uteis");
        }
    }
}
