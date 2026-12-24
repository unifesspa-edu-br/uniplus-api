using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class AdicionaAUnidadeDasBancasDaEtapa : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "unidade_das_bancas_codigo",
                schema: "selecao",
                table: "etapas_processo",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true,
                comment: "Código da unidade que cuida das bancas da etapa: cópia do cadastro feita ao salvar a etapa; ausente quando não declarada.");

            migrationBuilder.AddColumn<string>(
                name: "unidade_das_bancas_nome",
                schema: "selecao",
                table: "etapas_processo",
                type: "character varying(250)",
                maxLength: 250,
                nullable: true,
                comment: "Nome da unidade que cuida das bancas da etapa: cópia do cadastro feita ao salvar a etapa; ausente quando não declarada.");

            migrationBuilder.AddColumn<Guid>(
                name: "unidade_das_bancas_origem_id",
                schema: "selecao",
                table: "etapas_processo",
                type: "uuid",
                nullable: true,
                comment: "Identificador da unidade que cuida das bancas da etapa, copiado ao salvar a etapa; ausente quando não declarada.");

            migrationBuilder.AddColumn<string>(
                name: "unidade_das_bancas_sigla",
                schema: "selecao",
                table: "etapas_processo",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true,
                comment: "Sigla da unidade que cuida das bancas da etapa: cópia do cadastro feita ao salvar a etapa; ausente quando não declarada.");

            migrationBuilder.AddCheckConstraint(
                name: "ck_etapas_processo_unidade_das_bancas_completa",
                schema: "selecao",
                table: "etapas_processo",
                sql: "num_nulls(unidade_das_bancas_origem_id, unidade_das_bancas_codigo, unidade_das_bancas_sigla, unidade_das_bancas_nome) IN (0, 4)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_etapas_processo_unidade_das_bancas_completa",
                schema: "selecao",
                table: "etapas_processo");

            migrationBuilder.DropColumn(
                name: "unidade_das_bancas_codigo",
                schema: "selecao",
                table: "etapas_processo");

            migrationBuilder.DropColumn(
                name: "unidade_das_bancas_nome",
                schema: "selecao",
                table: "etapas_processo");

            migrationBuilder.DropColumn(
                name: "unidade_das_bancas_origem_id",
                schema: "selecao",
                table: "etapas_processo");

            migrationBuilder.DropColumn(
                name: "unidade_das_bancas_sigla",
                schema: "selecao",
                table: "etapas_processo");
        }
    }
}
