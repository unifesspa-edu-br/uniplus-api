using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class AdicionaTurmasDeIngressoAsOfertasDeCurso : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "identificador_do_curso_no_sistema_academico",
                schema: "configuracao",
                table: "ofertas_de_curso",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true,
                comment: "Identificador do curso no sistema acadêmico, quando informado.");

            migrationBuilder.CreateTable(
                name: "turmas_de_ingresso",
                schema: "configuracao",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador da turma no Uni+."),
                    oferta_curso_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Oferta à qual pertence a turma."),
                    numero = table.Column<int>(type: "integer", nullable: false, comment: "Número da turma, único na oferta e no ano."),
                    nome = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false, comment: "Nome informado para a turma."),
                    nome_para_comparacao = table.Column<string>(type: "text", nullable: false, comment: "Nome normalizado para comparação.", collation: "C"),
                    ano_de_ingresso = table.Column<int>(type: "integer", nullable: false, comment: "Ano de ingresso da turma."),
                    periodo_de_ingresso = table.Column<int>(type: "integer", nullable: false, comment: "Período de ingresso da turma."),
                    total_de_vagas = table.Column<int>(type: "integer", nullable: false, comment: "Vagas reservadas para a turma."),
                    identificador_do_curriculo_no_sistema_academico = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false, comment: "Identificador do currículo no sistema acadêmico."),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, comment: "Data e hora de criação do registro."),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true, comment: "Data e hora da última alteração, quando houver.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_turmas_de_ingresso", x => x.id);
                    table.CheckConstraint("ck_turmas_de_ingresso_ano", "ano_de_ingresso BETWEEN 2000 AND 2100");
                    table.CheckConstraint("ck_turmas_de_ingresso_curriculo", "length(btrim(identificador_do_curriculo_no_sistema_academico)) > 0");
                    table.CheckConstraint("ck_turmas_de_ingresso_nome", "length(btrim(nome)) > 0");
                    table.CheckConstraint("ck_turmas_de_ingresso_numero", "numero BETWEEN 1 AND 99");
                    table.CheckConstraint("ck_turmas_de_ingresso_periodo", "periodo_de_ingresso BETWEEN 1 AND 4");
                    table.CheckConstraint("ck_turmas_de_ingresso_vagas", "total_de_vagas > 0");
                    table.ForeignKey(
                        name: "fk_turmas_de_ingresso_oferta",
                        column: x => x.oferta_curso_id,
                        principalSchema: "configuracao",
                        principalTable: "ofertas_de_curso",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                },
                comment: "Turmas de ingresso declaradas para uma oferta de curso.");

            migrationBuilder.CreateIndex(
                name: "ux_turmas_de_ingresso_oferta_ano_numero",
                schema: "configuracao",
                table: "turmas_de_ingresso",
                columns: new[] { "oferta_curso_id", "ano_de_ingresso", "numero" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_turmas_de_ingresso_oferta_ano_periodo_nome",
                schema: "configuracao",
                table: "turmas_de_ingresso",
                columns: new[] { "oferta_curso_id", "ano_de_ingresso", "periodo_de_ingresso", "nome_para_comparacao" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "turmas_de_ingresso",
                schema: "configuracao");

            migrationBuilder.DropColumn(
                name: "identificador_do_curso_no_sistema_academico",
                schema: "configuracao",
                table: "ofertas_de_curso");
        }
    }
}
