using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class AdicionaTurmasDeIngressoDaOfertaDeCurso : Migration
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
                comment: "Identificador do curso no sistema acadêmico, usado no envio dos novos alunos; texto guardado sem interpretação. O código do curso continua em codigo_no_sistema_academico.");

            migrationBuilder.CreateTable(
                name: "turmas_de_ingresso",
                schema: "configuracao",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador da turma de ingresso no Uni+; é o que o envio ao sistema acadêmico cita."),
                    oferta_curso_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Oferta de curso a que a turma pertence."),
                    numero = table.Column<short>(type: "smallint", nullable: false, comment: "Número da turma, de 1 a 99; único na oferta e no ano de ingresso, e recomeça a cada ano."),
                    nome = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false, comment: "Nome da turma, sem espaços nas pontas; único na oferta, no ano e no período de ingresso."),
                    ano_de_ingresso = table.Column<short>(type: "smallint", nullable: false, comment: "Ano em que as pessoas entram, de 2000 a 2100."),
                    periodo_de_ingresso = table.Column<short>(type: "smallint", nullable: false, comment: "Período do calendário de 4 períodos do sistema acadêmico, de 1 a 4; 2 e 4 são os semestres regulares."),
                    total_de_vagas = table.Column<int>(type: "integer", nullable: false, comment: "Quantas vagas a turma tem, no mínimo 1; a soma das turmas do ano não passa das vagas anuais autorizadas da oferta."),
                    identificador_do_curriculo_no_sistema_academico = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false, comment: "Identificador do currículo no sistema acadêmico, informado pela gestão e guardado sem interpretação; nunca deduzido."),
                    created_by = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true, comment: "Identificador do responsável pela criação, quando disponível."),
                    updated_by = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true, comment: "Identificador do responsável pela última alteração, quando disponível."),
                    nome_para_comparacao = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false, computedColumnSql: "plataforma.normalizar_para_comparacao(nome)", stored: true, comment: "Forma normalizada de nome (sem acento e em minúsculas, pela função da plataforma), gerada pelo banco; sustenta a unicidade do nome.", collation: "C"),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, comment: "Data e hora de criação do registro."),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true, comment: "Data e hora da última alteração, quando houver.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_turmas_de_ingresso", x => x.id);
                    table.CheckConstraint("ck_turmas_de_ingresso_ano_de_ingresso", "ano_de_ingresso BETWEEN 2000 AND 2100");
                    table.CheckConstraint("ck_turmas_de_ingresso_curriculo", "identificador_do_curriculo_no_sistema_academico = btrim(identificador_do_curriculo_no_sistema_academico) AND identificador_do_curriculo_no_sistema_academico <> ''");
                    table.CheckConstraint("ck_turmas_de_ingresso_nome", "nome = btrim(nome) AND nome <> ''");
                    table.CheckConstraint("ck_turmas_de_ingresso_numero", "numero BETWEEN 1 AND 99");
                    table.CheckConstraint("ck_turmas_de_ingresso_periodo_de_ingresso", "periodo_de_ingresso BETWEEN 1 AND 4");
                    table.CheckConstraint("ck_turmas_de_ingresso_total_de_vagas", "total_de_vagas >= 1");
                    table.ForeignKey(
                        name: "fk_turmas_de_ingresso_ofertas_de_curso",
                        column: x => x.oferta_curso_id,
                        principalSchema: "configuracao",
                        principalTable: "ofertas_de_curso",
                        principalColumn: "id");
                },
                comment: "Turma de ingresso declarada na oferta de curso: quantas vagas há em cada entrada, em que ano e período do calendário do sistema acadêmico, e com que currículo.");

            migrationBuilder.CreateIndex(
                name: "ux_turmas_de_ingresso_nome_no_periodo",
                schema: "configuracao",
                table: "turmas_de_ingresso",
                columns: new[] { "nome_para_comparacao", "oferta_curso_id", "ano_de_ingresso", "periodo_de_ingresso" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_turmas_de_ingresso_numero_no_ano",
                schema: "configuracao",
                table: "turmas_de_ingresso",
                columns: new[] { "oferta_curso_id", "ano_de_ingresso", "numero" },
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
