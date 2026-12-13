using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class UnificaIdentidadeDasBancas : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ux_bancas_requeridas_processo_chave_local",
                schema: "selecao",
                table: "bancas_requeridas");

            migrationBuilder.DropIndex(
                name: "ux_bancas_da_etapa_processo_chave_local",
                schema: "selecao",
                table: "bancas_da_etapa");

            migrationBuilder.AddColumn<string>(
                name: "lugar",
                schema: "selecao",
                table: "bancas_requeridas",
                type: "character varying(5)",
                maxLength: 5,
                nullable: false,
                computedColumnSql: "'FASE'::character varying",
                stored: true,
                comment: "Indica se a banca foi declarada numa fase ou numa etapa.");

            migrationBuilder.AddColumn<string>(
                name: "lugar",
                schema: "selecao",
                table: "bancas_da_etapa",
                type: "character varying(5)",
                maxLength: 5,
                nullable: false,
                computedColumnSql: "'ETAPA'::character varying",
                stored: true,
                comment: "Indica se a banca foi declarada numa fase ou numa etapa.");

            migrationBuilder.CreateTable(
                name: "bancas",
                schema: "selecao",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identifica a banca no processo seletivo."),
                    chave_local = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false, comment: "Código da banca dentro do processo seletivo, escrito por quem configura."),
                    lugar = table.Column<string>(type: "character varying(5)", maxLength: 5, nullable: false, comment: "Indica se a banca foi declarada numa fase ou numa etapa. Códigos: FASE, ETAPA."),
                    processo_seletivo_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Processo seletivo ao qual a banca pertence.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_bancas", x => x.id);
                    table.UniqueConstraint("uq_bancas_id_processo_lugar", x => new { x.id, x.processo_seletivo_id, x.lugar });
                    table.CheckConstraint("ck_bancas_lugar", "lugar IN ('FASE', 'ETAPA')");
                    table.ForeignKey(
                        name: "fk_bancas_processo",
                        column: x => x.processo_seletivo_id,
                        principalSchema: "selecao",
                        principalTable: "processos_seletivos",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                },
                comment: "Identifica as bancas do processo seletivo, declaradas numa fase ou numa etapa.");

            migrationBuilder.CreateIndex(
                name: "ux_bancas_processo_chave_local",
                schema: "selecao",
                table: "bancas",
                columns: new[] { "processo_seletivo_id", "chave_local" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // ADR-0054: a reversão é feita por nova migration; apagar a tabela das identidades das bancas desfaria a unicidade por processo já gravada.
        }
    }
}
