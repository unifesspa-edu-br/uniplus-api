using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class AdicionaRecursoApresentado : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("SET LOCAL lock_timeout = '5s';");
            migrationBuilder.Sql("LOCK TABLE selecao.inscricoes IN ACCESS EXCLUSIVE MODE;");
            migrationBuilder.Sql("LOCK TABLE selecao.preenchimentos_do_formulario IN ACCESS EXCLUSIVE MODE;");
            migrationBuilder.Sql("LOCK TABLE selecao.arquivos_da_apresentacao IN ACCESS EXCLUSIVE MODE;");
            migrationBuilder.Sql("LOCK TABLE selecao.comprovantes_inscricao IN SHARE ROW EXCLUSIVE MODE;");
            migrationBuilder.Sql("LOCK TABLE selecao.prazos_de_recurso IN SHARE ROW EXCLUSIVE MODE;");

            migrationBuilder.DropCheckConstraint(
                name: "ck_arquivos_da_apresentacao_apresentado",
                schema: "selecao",
                table: "arquivos_da_apresentacao");

            migrationBuilder.AddColumn<Guid>(
                name: "prazo_de_recurso_id",
                schema: "selecao",
                table: "preenchimentos_do_formulario",
                type: "uuid",
                nullable: true,
                comment: "Prazo de recurso em que os documentos do preenchimento são enviados; vazio fora de recurso.");

            migrationBuilder.AlterColumn<DateTimeOffset>(
                name: "apresentado_em",
                schema: "selecao",
                table: "arquivos_da_apresentacao",
                type: "timestamp with time zone",
                nullable: true,
                comment: "Quando o arquivo passou a constar do que a pessoa apresentou: o fim do prazo do formulário ou a gravação da versão do recurso. Não muda depois.",
                oldClrType: typeof(DateTimeOffset),
                oldType: "timestamp with time zone",
                oldNullable: true,
                oldComment: "Recebe o fim do prazo e permanece se ele for reaberto.");

            migrationBuilder.AddUniqueConstraint(
                name: "uq_inscricoes_id_processo",
                schema: "selecao",
                table: "inscricoes",
                columns: new[] { "id", "processo_seletivo_id" });

            migrationBuilder.CreateTable(
                name: "recursos_apresentados",
                schema: "selecao",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador do recurso."),
                    processo_seletivo_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Processo seletivo da inscrição e do prazo."),
                    inscricao_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Inscrição de quem recorre."),
                    prazo_de_recurso_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Prazo em que o recurso foi apresentado."),
                    comprovante_inscricao_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Último comprovante da inscrição na apresentação do recurso; guarda os dados da inscrição daquele momento."),
                    apresentado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, comment: "Instante da primeira apresentação.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_recursos_apresentados", x => x.id);
                    table.UniqueConstraint("uq_recursos_apresentados_id_processo_inscricao", x => new { x.id, x.processo_seletivo_id, x.inscricao_id });
                    table.ForeignKey(
                        name: "fk_recursos_apresentados_comprovante",
                        column: x => x.comprovante_inscricao_id,
                        principalSchema: "selecao",
                        principalTable: "comprovantes_inscricao",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_recursos_apresentados_inscricao",
                        columns: x => new { x.inscricao_id, x.processo_seletivo_id },
                        principalSchema: "selecao",
                        principalTable: "inscricoes",
                        principalColumns: new[] { "id", "processo_seletivo_id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_recursos_apresentados_prazo",
                        columns: x => new { x.prazo_de_recurso_id, x.processo_seletivo_id },
                        principalSchema: "selecao",
                        principalTable: "prazos_de_recurso",
                        principalColumns: new[] { "id", "processo_seletivo_id" },
                        onDelete: ReferentialAction.Restrict);
                },
                comment: "Recurso que a pessoa candidata apresentou num prazo. A linha nunca é alterada nem apagada; o conteúdo fica nas versões.");

            migrationBuilder.CreateTable(
                name: "decisoes_recorridas",
                schema: "selecao",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador da decisão contestada no recurso."),
                    recurso_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Recurso que contesta a decisão."),
                    processo_seletivo_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Processo seletivo do recurso."),
                    inscricao_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Inscrição do recurso."),
                    tipo_fase_origem_id = table.Column<Guid>(type: "uuid", nullable: true, comment: "Fase que tomou a decisão; nulo quando foi uma etapa."),
                    etapa_processo_id = table.Column<Guid>(type: "uuid", nullable: true, comment: "Etapa que tomou a decisão; nulo quando foi a fase."),
                    tipo_de_decisao = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false, comment: "Tipo da decisão. Códigos: ISENCAO_DA_TAXA, HOMOLOGACAO_DAS_INSCRICOES, ANALISE_DOCUMENTAL, HETEROIDENTIFICACAO, AVALIACAO_BIOPSICOSSOCIAL, CLASSIFICACAO, GABARITO_DA_PROVA, NOTA_DA_ETAPA."),
                    tipo_do_alvo = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true, comment: "O que o recurso contesta dentro da decisão; nulo quando contesta a decisão inteira. Códigos: ITEM_AVALIACAO, AREA_ENEM."),
                    alvo = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true, comment: "Item de avaliação ou área do ENEM contestada."),
                    chamada_id = table.Column<Guid>(type: "uuid", nullable: true, comment: "Chamada em que a decisão foi tomada; nulo quando a decisão não é de uma chamada."),
                    versao_em_que_entrou = table.Column<int>(type: "integer", nullable: false, comment: "Número da versão do recurso em que a decisão passou a ser contestada.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_decisoes_recorridas", x => x.id);
                    table.UniqueConstraint("uq_decisoes_recorridas_id_processo_inscricao", x => new { x.id, x.processo_seletivo_id, x.inscricao_id });
                    table.CheckConstraint("ck_decisoes_recorridas_alvo", "(tipo_do_alvo IS NULL) = (alvo IS NULL)");
                    table.CheckConstraint("ck_decisoes_recorridas_lugar", "num_nonnulls(tipo_fase_origem_id, etapa_processo_id) = 1");
                    table.CheckConstraint("ck_decisoes_recorridas_versao", "versao_em_que_entrou >= 1");
                    table.ForeignKey(
                        name: "fk_decisoes_recorridas_recurso",
                        columns: x => new { x.recurso_id, x.processo_seletivo_id, x.inscricao_id },
                        principalSchema: "selecao",
                        principalTable: "recursos_apresentados",
                        principalColumns: new[] { "id", "processo_seletivo_id", "inscricao_id" },
                        onDelete: ReferentialAction.Restrict);
                },
                comment: "Decisão que um recurso contesta. Entra com uma versão do recurso e nunca é alterada nem apagada.");

            migrationBuilder.CreateTable(
                name: "versoes_do_recurso",
                schema: "selecao",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador da versão."),
                    recurso_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Recurso a que a versão pertence."),
                    numero = table.Column<int>(type: "integer", nullable: false, comment: "Posição da versão no recurso, a partir de 1; vale a de maior número."),
                    apresentada_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, comment: "Instante em que a versão foi enviada."),
                    hash_integridade = table.Column<string>(type: "character(64)", fixedLength: true, maxLength: 64, nullable: false, comment: "SHA-256 do que identifica a versão, mostrado no comprovante como código de verificação."),
                    conteudo_cifrado = table.Column<byte[]>(type: "bytea", nullable: false, comment: "Respostas, aceites e relação dos documentos da versão, guardados cifrados."),
                    conteudo_hmac = table.Column<byte[]>(type: "bytea", nullable: false, comment: "HMAC que prende o conteúdo cifrado a esta versão.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_versoes_do_recurso", x => x.id);
                    table.CheckConstraint("ck_versoes_do_recurso_numero", "numero >= 1");
                    table.ForeignKey(
                        name: "fk_versoes_do_recurso_recurso",
                        column: x => x.recurso_id,
                        principalSchema: "selecao",
                        principalTable: "recursos_apresentados",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                },
                comment: "Versão de um recurso, com o conteúdo completo daquele envio. É também o comprovante; nunca é alterada nem apagada.");

            migrationBuilder.CreateIndex(
                name: "ix_preenchimentos_do_formulario_prazo_de_recurso",
                schema: "selecao",
                table: "preenchimentos_do_formulario",
                column: "prazo_de_recurso_id");

            migrationBuilder.CreateIndex(
                name: "ux_preenchimentos_do_formulario_inscricao_prazo",
                schema: "selecao",
                table: "preenchimentos_do_formulario",
                columns: new[] { "inscricao_id", "prazo_de_recurso_id" },
                unique: true,
                filter: "prazo_de_recurso_id IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "ck_preenchimentos_do_formulario_recurso_e_prazo",
                schema: "selecao",
                table: "preenchimentos_do_formulario",
                sql: "motivo <> 'FORMULARIO' OR (recurso_id IS NULL) = (prazo_de_recurso_id IS NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_arquivos_da_apresentacao_apresentado",
                schema: "selecao",
                table: "arquivos_da_apresentacao",
                sql: "apresentado_em IS NULL OR (situacao <> 'PENDENTE' AND apresentacao_correcao_id IS NULL)");

            migrationBuilder.CreateIndex(
                name: "ix_decisoes_recorridas_recurso_processo_inscricao",
                schema: "selecao",
                table: "decisoes_recorridas",
                columns: new[] { "recurso_id", "processo_seletivo_id", "inscricao_id" });

            migrationBuilder.CreateIndex(
                name: "ux_decisoes_recorridas_recurso_decisao",
                schema: "selecao",
                table: "decisoes_recorridas",
                columns: new[] { "recurso_id", "tipo_fase_origem_id", "etapa_processo_id", "tipo_de_decisao", "tipo_do_alvo", "alvo", "chamada_id" },
                unique: true)
                .Annotation("Npgsql:NullsDistinct", false);

            migrationBuilder.CreateIndex(
                name: "ix_recursos_apresentados_comprovante",
                schema: "selecao",
                table: "recursos_apresentados",
                column: "comprovante_inscricao_id");

            migrationBuilder.CreateIndex(
                name: "ix_recursos_apresentados_inscricao_processo",
                schema: "selecao",
                table: "recursos_apresentados",
                columns: new[] { "inscricao_id", "processo_seletivo_id" });

            migrationBuilder.CreateIndex(
                name: "ix_recursos_apresentados_prazo_processo",
                schema: "selecao",
                table: "recursos_apresentados",
                columns: new[] { "prazo_de_recurso_id", "processo_seletivo_id" });

            migrationBuilder.CreateIndex(
                name: "ux_recursos_apresentados_inscricao_prazo",
                schema: "selecao",
                table: "recursos_apresentados",
                columns: new[] { "inscricao_id", "prazo_de_recurso_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_versoes_do_recurso_recurso_numero",
                schema: "selecao",
                table: "versoes_do_recurso",
                columns: new[] { "recurso_id", "numero" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "fk_preenchimentos_do_formulario_prazos_de_recurso",
                schema: "selecao",
                table: "preenchimentos_do_formulario",
                column: "prazo_de_recurso_id",
                principalSchema: "selecao",
                principalTable: "prazos_de_recurso",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            throw new InvalidOperationException("A reversão é feita por nova migration.");
        }
    }
}
