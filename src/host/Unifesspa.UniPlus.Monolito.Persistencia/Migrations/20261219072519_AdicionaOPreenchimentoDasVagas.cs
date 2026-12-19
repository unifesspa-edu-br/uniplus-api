using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class AdicionaOPreenchimentoDasVagas : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_regras_do_catalogo_tipo",
                schema: "selecao",
                table: "regras_do_catalogo");

            migrationBuilder.AlterColumn<string>(
                name: "tipo",
                schema: "selecao",
                table: "regras_do_catalogo",
                type: "character varying(48)",
                maxLength: 48,
                nullable: false,
                comment: "Tipo da regra no catálogo. Códigos: REGRA_CALCULO, REGRA_ARREDONDAMENTO, REGRA_ELIMINACAO, REGRA_FADA, CRITERIO_DESEMPATE, CRITERIO_REMANEJAMENTO, REGRA_ORDEM_ALOCACAO, REGRA_ELEGIBILIDADE, REGRA_DISTRIBUICAO_VAGAS, REGRA_AJUSTE_DISTRIBUICAO_VAGAS, REGRA_PRAZO_RECURSO, CONVENCAO_CONTAGEM_PRAZO, REGRA_APURACAO_AVALIACAO, REGRA_PROCEDIMENTO_RECURSO, REGRA_OCUPACAO_VAGAS, REGRA_QUADRO_REMANEJAMENTO, REGRA_MOMENTO_REMANEJAMENTO.",
                oldClrType: typeof(string),
                oldType: "character varying(48)",
                oldMaxLength: 48,
                oldComment: "Tipo da regra no catálogo. Códigos: REGRA_CALCULO, REGRA_ARREDONDAMENTO, REGRA_ELIMINACAO, REGRA_FADA, CRITERIO_DESEMPATE, CRITERIO_REMANEJAMENTO, REGRA_ORDEM_ALOCACAO, REGRA_ELEGIBILIDADE, REGRA_DISTRIBUICAO_VAGAS, REGRA_AJUSTE_DISTRIBUICAO_VAGAS, REGRA_PRAZO_RECURSO, CONVENCAO_CONTAGEM_PRAZO, REGRA_APURACAO_AVALIACAO, REGRA_PROCEDIMENTO_RECURSO.");

            migrationBuilder.CreateTable(
                name: "preenchimentos_das_vagas",
                schema: "selecao",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador do preenchimento das vagas."),
                    processo_seletivo_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador do processo seletivo."),
                    regra_de_ocupacao_codigo = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false, comment: "Código da regra de ocupação."),
                    regra_de_ocupacao_versao = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false, comment: "Versão da regra de ocupação."),
                    regra_de_ocupacao_hash = table.Column<string>(type: "character(64)", fixedLength: true, maxLength: 64, nullable: false, comment: "Resumo da regra de ocupação."),
                    regra_do_quadro_codigo = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false, comment: "Código da regra do quadro."),
                    regra_do_quadro_versao = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false, comment: "Versão da regra do quadro."),
                    regra_do_quadro_hash = table.Column<string>(type: "character(64)", fixedLength: true, maxLength: 64, nullable: false, comment: "Resumo da regra do quadro."),
                    regra_do_momento_codigo = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true, comment: "Código da regra do momento."),
                    regra_do_momento_versao = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true, comment: "Versão da regra do momento."),
                    regra_do_momento_hash = table.Column<string>(type: "character(64)", fixedLength: true, maxLength: 64, nullable: true, comment: "Resumo da regra do momento."),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, comment: "Data e hora de criação do registro."),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true, comment: "Data e hora da última alteração, quando houver.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_preenchimentos_das_vagas", x => x.id);
                    table.ForeignKey(
                        name: "fk_preenchimentos_das_vagas_processo",
                        column: x => x.processo_seletivo_id,
                        principalSchema: "selecao",
                        principalTable: "processos_seletivos",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                },
                comment: "Preenchimento das vagas do processo seletivo.");

            migrationBuilder.CreateTable(
                name: "linhas_de_remanejamento",
                schema: "selecao",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador da linha de remanejamento."),
                    preenchimento_das_vagas_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador do registro ao qual pertence."),
                    posicao = table.Column<int>(type: "integer", nullable: false, comment: "Posição na sequência."),
                    modalidade_codigo = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false, comment: "Código da modalidade."),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, comment: "Data e hora de criação do registro."),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true, comment: "Data e hora da última alteração, quando houver.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_linhas_de_remanejamento", x => x.id);
                    table.CheckConstraint("ck_linhas_de_remanejamento_positiva", "posicao >= 1");
                    table.ForeignKey(
                        name: "fk_linhas_de_remanejamento_preenchimento",
                        column: x => x.preenchimento_das_vagas_id,
                        principalSchema: "selecao",
                        principalTable: "preenchimentos_das_vagas",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                },
                comment: "Registro de linha de remanejamento.");

            migrationBuilder.CreateTable(
                name: "posicoes_da_ordem_de_ocupacao",
                schema: "selecao",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador da posição na ordem de ocupação."),
                    preenchimento_das_vagas_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador do registro ao qual pertence."),
                    posicao = table.Column<int>(type: "integer", nullable: false, comment: "Posição na sequência."),
                    modalidade_codigo = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false, comment: "Código da modalidade."),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, comment: "Data e hora de criação do registro."),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true, comment: "Data e hora da última alteração, quando houver.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_posicoes_da_ordem_de_ocupacao", x => x.id);
                    table.CheckConstraint("ck_posicoes_da_ordem_de_ocupacao_positiva", "posicao >= 1");
                    table.ForeignKey(
                        name: "fk_posicoes_da_ordem_de_ocupacao_preenchimento",
                        column: x => x.preenchimento_das_vagas_id,
                        principalSchema: "selecao",
                        principalTable: "preenchimentos_das_vagas",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                },
                comment: "Registro de posição na ordem de ocupação.");

            migrationBuilder.CreateTable(
                name: "destinos_da_vaga_remanejada",
                schema: "selecao",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador da destino da vaga remanejada."),
                    linha_de_remanejamento_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador do registro ao qual pertence."),
                    ordem = table.Column<int>(type: "integer", nullable: false, comment: "Posição na sequência."),
                    modalidade_codigo = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false, comment: "Código da modalidade."),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, comment: "Data e hora de criação do registro."),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true, comment: "Data e hora da última alteração, quando houver.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_destinos_da_vaga_remanejada", x => x.id);
                    table.CheckConstraint("ck_destinos_da_vaga_remanejada_positiva", "ordem >= 1");
                    table.ForeignKey(
                        name: "fk_destinos_da_vaga_remanejada_linha",
                        column: x => x.linha_de_remanejamento_id,
                        principalSchema: "selecao",
                        principalTable: "linhas_de_remanejamento",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                },
                comment: "Registro de destino da vaga remanejada.");

            migrationBuilder.InsertData(
                schema: "selecao",
                table: "regras_do_catalogo",
                columns: new[] { "id", "base_legal", "codigo", "created_at", "declaracao_da_regra", "hash", "invariantes", "tipo", "updated_at", "versao" },
                values: new object[,]
                {
                    { new Guid("d0a00000-0000-7000-8000-000000000042"), "Portaria Normativa MEC nº 18/2012, art. 14, § 3º (red. Portarias Normativas MEC nº 2.027/2023 e nº 1.127/2024)", "OCUPACAO_LEI_12711", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "{\"ordem_de_ocupacao\":[\"AC\",\"LI_EP\",\"LI_PCD\",\"LI_Q\",\"LI_PPI\",\"LB_EP\",\"LB_PCD\",\"LB_Q\",\"LB_PPI\"]}", "bebfbcc51ee145959cd190264bc1e2d587582b392c95327fdffc973d2e4e9c0d", "[\"cada modalidade aparece uma única vez\",\"a ordem cobre exatamente as modalidades da distribuição\",\"o Quadro 3 do edital não é ordem de ocupação\"]", "REGRA_OCUPACAO_VAGAS", null, "v1" },
                    { new Guid("d0a00000-0000-7000-8000-000000000043"), "Portaria Normativa MEC nº 18/2012, art. 14, § 3º (red. Portarias Normativas MEC nº 2.027/2023 e nº 1.127/2024); AC_PCD logo depois da ampla concorrência, por definição do CEPS e da CGA em 17/12/2026", "OCUPACAO_LEI_12711_COM_AMPLA_CONCORRENCIA_E_PESSOA_COM_DEFICIENCIA", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "{\"ordem_de_ocupacao\":[\"AC\",\"AC_PCD\",\"LI_EP\",\"LI_PCD\",\"LI_Q\",\"LI_PPI\",\"LB_EP\",\"LB_PCD\",\"LB_Q\",\"LB_PPI\"]}", "8f3c12b1e367ae4436af2b95b91a26ae8df54772f7879d7a2f0c8432ddd013c0", "[\"cada modalidade aparece uma única vez\",\"a ordem cobre exatamente as modalidades da distribuição\",\"o Quadro 3 do edital não é ordem de ocupação\"]", "REGRA_OCUPACAO_VAGAS", null, "v1" },
                    { new Guid("d0a00000-0000-7000-8000-000000000044"), "Portaria Normativa MEC nº 18/2012, art. 14, § 3º (red. Portarias Normativas MEC nº 2.027/2023 e nº 1.127/2024); AC_PCD logo depois da ampla concorrência, por definição do CEPS e da CGA em 17/12/2026", "OCUPACAO_COM_AMPLA_CONCORRENCIA_E_PESSOA_COM_DEFICIENCIA", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "{\"ordem_de_ocupacao\":[\"AC\",\"AC_PCD\"]}", "8e03204f01305f9630fdc2033c4e1e0b689949d76e7901571c9cbed2ae0b7693", "[\"cada modalidade aparece uma única vez\",\"a ordem cobre exatamente as modalidades da distribuição\",\"o Quadro 3 do edital não é ordem de ocupação\"]", "REGRA_OCUPACAO_VAGAS", null, "v1" },
                    { new Guid("d0a00000-0000-7000-8000-000000000045"), "Definição do CEPS e da CGA em 17/12/2026 (ordem de ocupação do conjunto por acréscimo: AC_I e AC_Q)", "OCUPACAO_POR_ACRESCIMO_INDIGENA_E_QUILOMBOLA", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "{\"ordem_de_ocupacao\":[\"AC_I\",\"AC_Q\"]}", "fe016cf0dd83b99d2cd28f1c32bc3d4938a891fe7b24a3097ec6d03a4a95beb6", "[\"cada modalidade aparece uma única vez\",\"a ordem cobre exatamente as modalidades da distribuição\",\"o Quadro 3 do edital não é ordem de ocupação\"]", "REGRA_OCUPACAO_VAGAS", null, "v1" },
                    { new Guid("d0a00000-0000-7000-8000-000000000046"), "Ordem declarada pelo processo, no edital", "OCUPACAO_NA_ORDEM_DECLARADA", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "{\"ordem_de_ocupacao\":null}", "f507fc542468f58782790f95ea4a84dce6b31e37c72818dcbbcb20a0fbb4c97b", "[\"cada modalidade aparece uma única vez\",\"a ordem é declarada pelo processo e cobre exatamente as modalidades ofertadas\",\"o Quadro 3 do edital não é ordem de ocupação\"]", "REGRA_OCUPACAO_VAGAS", null, "v1" },
                    { new Guid("d0a00000-0000-7000-8000-000000000047"), "Portaria MEC nº 704/2025 (DOU 20/10/2025, Seção 1, p. 36-37), art. 2º e Anexo — insere o art. 20-A na Portaria Normativa MEC nº 21/2012; Lei 12.711/2012 art. 3º §1º (red. Lei 14.723/2023)", "QUADRO_REMANEJAMENTO_LEI_12711", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "{\"quadro_de_remanejamento\":[{\"modalidade\":\"AC\"},{\"modalidade\":\"LI_EP\",\"destinos\":[\"LB_PPI\",\"LB_Q\",\"LB_PCD\",\"LB_EP\",\"LI_PPI\",\"LI_Q\",\"LI_PCD\",\"AC\"]},{\"modalidade\":\"LI_PCD\",\"destinos\":[\"LB_PPI\",\"LB_Q\",\"LB_PCD\",\"LB_EP\",\"LI_PPI\",\"LI_Q\",\"LI_EP\",\"AC\"]},{\"modalidade\":\"LI_Q\",\"destinos\":[\"LB_PPI\",\"LB_Q\",\"LB_PCD\",\"LB_EP\",\"LI_PPI\",\"LI_PCD\",\"LI_EP\",\"AC\"]},{\"modalidade\":\"LI_PPI\",\"destinos\":[\"LB_PPI\",\"LB_Q\",\"LB_PCD\",\"LB_EP\",\"LI_Q\",\"LI_PCD\",\"LI_EP\",\"AC\"]},{\"modalidade\":\"LB_EP\",\"destinos\":[\"LB_PPI\",\"LB_Q\",\"LB_PCD\",\"LI_PPI\",\"LI_Q\",\"LI_PCD\",\"LI_EP\",\"AC\"]},{\"modalidade\":\"LB_PCD\",\"destinos\":[\"LB_PPI\",\"LB_Q\",\"LB_EP\",\"LI_PPI\",\"LI_Q\",\"LI_PCD\",\"LI_EP\",\"AC\"]},{\"modalidade\":\"LB_Q\",\"destinos\":[\"LB_PPI\",\"LB_PCD\",\"LB_EP\",\"LI_PPI\",\"LI_Q\",\"LI_PCD\",\"LI_EP\",\"AC\"]},{\"modalidade\":\"LB_PPI\",\"destinos\":[\"LB_Q\",\"LB_PCD\",\"LB_EP\",\"LI_PPI\",\"LI_Q\",\"LI_PCD\",\"LI_EP\",\"AC\"]}]}", "7f77d7d5e26b53b9dfb98c673f0dfdef90ff8f255cb37bcc89e4b2cc81616081", "[\"cada modalidade aparece em exatamente uma linha\",\"os destinos não se repetem e são diferentes da própria modalidade\",\"todo destino pertence ao conjunto de modalidades\",\"o último destino de cada linha das cotas da lei é AC\"]", "REGRA_QUADRO_REMANEJAMENTO", null, "v1" },
                    { new Guid("d0a00000-0000-7000-8000-000000000048"), "Portaria MEC nº 704/2025 (DOU 20/10/2025, Seção 1, p. 36-37), art. 2º e Anexo — insere o art. 20-A na Portaria Normativa MEC nº 21/2012; Lei 12.711/2012 art. 3º §1º (red. Lei 14.723/2023); Res. CONSEPE 967/2026, art. 1º (AC_PCD com destino AC)", "QUADRO_REMANEJAMENTO_LEI_12711_COM_AMPLA_CONCORRENCIA_E_PESSOA_COM_DEFICIENCIA", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "{\"quadro_de_remanejamento\":[{\"modalidade\":\"AC\"},{\"modalidade\":\"AC_PCD\",\"destinos\":[\"AC\"]},{\"modalidade\":\"LI_EP\",\"destinos\":[\"LB_PPI\",\"LB_Q\",\"LB_PCD\",\"LB_EP\",\"LI_PPI\",\"LI_Q\",\"LI_PCD\",\"AC\"]},{\"modalidade\":\"LI_PCD\",\"destinos\":[\"LB_PPI\",\"LB_Q\",\"LB_PCD\",\"LB_EP\",\"LI_PPI\",\"LI_Q\",\"LI_EP\",\"AC\"]},{\"modalidade\":\"LI_Q\",\"destinos\":[\"LB_PPI\",\"LB_Q\",\"LB_PCD\",\"LB_EP\",\"LI_PPI\",\"LI_PCD\",\"LI_EP\",\"AC\"]},{\"modalidade\":\"LI_PPI\",\"destinos\":[\"LB_PPI\",\"LB_Q\",\"LB_PCD\",\"LB_EP\",\"LI_Q\",\"LI_PCD\",\"LI_EP\",\"AC\"]},{\"modalidade\":\"LB_EP\",\"destinos\":[\"LB_PPI\",\"LB_Q\",\"LB_PCD\",\"LI_PPI\",\"LI_Q\",\"LI_PCD\",\"LI_EP\",\"AC\"]},{\"modalidade\":\"LB_PCD\",\"destinos\":[\"LB_PPI\",\"LB_Q\",\"LB_EP\",\"LI_PPI\",\"LI_Q\",\"LI_PCD\",\"LI_EP\",\"AC\"]},{\"modalidade\":\"LB_Q\",\"destinos\":[\"LB_PPI\",\"LB_PCD\",\"LB_EP\",\"LI_PPI\",\"LI_Q\",\"LI_PCD\",\"LI_EP\",\"AC\"]},{\"modalidade\":\"LB_PPI\",\"destinos\":[\"LB_Q\",\"LB_PCD\",\"LB_EP\",\"LI_PPI\",\"LI_Q\",\"LI_PCD\",\"LI_EP\",\"AC\"]}]}", "231f1f179e59d9dea989f8c3a42c1c0596ef16ea09c87e0242132984b1356cb5", "[\"cada modalidade aparece em exatamente uma linha\",\"os destinos não se repetem e são diferentes da própria modalidade\",\"todo destino pertence ao conjunto de modalidades\",\"o último destino de cada linha das cotas da lei é AC\"]", "REGRA_QUADRO_REMANEJAMENTO", null, "v1" },
                    { new Guid("d0a00000-0000-7000-8000-000000000049"), "Portaria MEC nº 704/2025 (DOU 20/10/2025, Seção 1, p. 36-37), art. 2º e Anexo — insere o art. 20-A na Portaria Normativa MEC nº 21/2012; Lei 12.711/2012 art. 3º §1º (red. Lei 14.723/2023); Res. CONSEPE 967/2026, art. 1º (AC_PCD com destino AC)", "QUADRO_REMANEJAMENTO_COM_AMPLA_CONCORRENCIA_E_PESSOA_COM_DEFICIENCIA", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "{\"quadro_de_remanejamento\":[{\"modalidade\":\"AC\"},{\"modalidade\":\"AC_PCD\",\"destinos\":[\"AC\"]}]}", "cfe86345e399b1bac33b1d5969e65deb5bfd237f7595e158c5218b04edf1ab44", "[\"cada modalidade aparece em exatamente uma linha\",\"os destinos não se repetem e são diferentes da própria modalidade\",\"todo destino pertence ao conjunto de modalidades\"]", "REGRA_QUADRO_REMANEJAMENTO", null, "v1" },
                    { new Guid("d0a00000-0000-7000-8000-000000000050"), "Res. CONSEPE 967/2026, art. 2º, I e II; AC_I e AC_Q remanejam somente entre si (UNI-REQ-0141)", "QUADRO_REMANEJAMENTO_POR_ACRESCIMO_INDIGENA_E_QUILOMBOLA", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "{\"quadro_de_remanejamento\":[{\"modalidade\":\"AC_I\",\"destinos\":[\"AC_Q\"]},{\"modalidade\":\"AC_Q\",\"destinos\":[\"AC_I\"]}]}", "c1be39bea8a3c2de75878c717e49fe252a37c3feea877451cf65a3698ee3e7f2", "[\"cada modalidade aparece em exatamente uma linha\",\"os destinos não se repetem e são diferentes da própria modalidade\",\"todo destino pertence ao conjunto de modalidades\"]", "REGRA_QUADRO_REMANEJAMENTO", null, "v1" },
                    { new Guid("d0a00000-0000-7000-8000-000000000051"), "Regra de remanejamento do cadastro da modalidade ofertada", "QUADRO_REMANEJAMENTO_DO_CADASTRO_DAS_MODALIDADES", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "{\"quadro_de_remanejamento\":null}", "3161c81de9f7d1b821570c3c5faf5af0fe6d763d21cf65e67685a1379d2935cb", "[\"cada modalidade aparece em exatamente uma linha\",\"os destinos não se repetem e são diferentes da própria modalidade\",\"todo destino pertence ao conjunto de modalidades\",\"cada linha corresponde à regra de remanejamento do cadastro da modalidade ofertada\"]", "REGRA_QUADRO_REMANEJAMENTO", null, "v1" }
                });

            migrationBuilder.AddCheckConstraint(
                name: "ck_regras_do_catalogo_tipo",
                schema: "selecao",
                table: "regras_do_catalogo",
                sql: "tipo IN ('REGRA_CALCULO', 'REGRA_ARREDONDAMENTO', 'REGRA_ELIMINACAO', 'REGRA_FADA', 'CRITERIO_DESEMPATE', 'CRITERIO_REMANEJAMENTO', 'REGRA_ORDEM_ALOCACAO', 'REGRA_ELEGIBILIDADE', 'REGRA_DISTRIBUICAO_VAGAS', 'REGRA_AJUSTE_DISTRIBUICAO_VAGAS', 'REGRA_PRAZO_RECURSO', 'CONVENCAO_CONTAGEM_PRAZO', 'REGRA_APURACAO_AVALIACAO', 'REGRA_PROCEDIMENTO_RECURSO', 'REGRA_OCUPACAO_VAGAS', 'REGRA_QUADRO_REMANEJAMENTO', 'REGRA_MOMENTO_REMANEJAMENTO')");

            migrationBuilder.CreateIndex(
                name: "ux_destinos_da_vaga_remanejada_modalidade",
                schema: "selecao",
                table: "destinos_da_vaga_remanejada",
                columns: new[] { "linha_de_remanejamento_id", "modalidade_codigo" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_destinos_da_vaga_remanejada_posicao",
                schema: "selecao",
                table: "destinos_da_vaga_remanejada",
                columns: new[] { "linha_de_remanejamento_id", "ordem" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_linhas_de_remanejamento_modalidade",
                schema: "selecao",
                table: "linhas_de_remanejamento",
                columns: new[] { "preenchimento_das_vagas_id", "modalidade_codigo" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_linhas_de_remanejamento_posicao",
                schema: "selecao",
                table: "linhas_de_remanejamento",
                columns: new[] { "preenchimento_das_vagas_id", "posicao" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_posicoes_da_ordem_de_ocupacao_modalidade",
                schema: "selecao",
                table: "posicoes_da_ordem_de_ocupacao",
                columns: new[] { "preenchimento_das_vagas_id", "modalidade_codigo" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_posicoes_da_ordem_de_ocupacao_posicao",
                schema: "selecao",
                table: "posicoes_da_ordem_de_ocupacao",
                columns: new[] { "preenchimento_das_vagas_id", "posicao" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_preenchimentos_das_vagas_processo",
                schema: "selecao",
                table: "preenchimentos_das_vagas",
                column: "processo_seletivo_id",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "destinos_da_vaga_remanejada",
                schema: "selecao");

            migrationBuilder.DropTable(
                name: "posicoes_da_ordem_de_ocupacao",
                schema: "selecao");

            migrationBuilder.DropTable(
                name: "linhas_de_remanejamento",
                schema: "selecao");

            migrationBuilder.DropTable(
                name: "preenchimentos_das_vagas",
                schema: "selecao");

            migrationBuilder.DropCheckConstraint(
                name: "ck_regras_do_catalogo_tipo",
                schema: "selecao",
                table: "regras_do_catalogo");

            migrationBuilder.DeleteData(
                schema: "selecao",
                table: "regras_do_catalogo",
                keyColumn: "id",
                keyValue: new Guid("d0a00000-0000-7000-8000-000000000042"));

            migrationBuilder.DeleteData(
                schema: "selecao",
                table: "regras_do_catalogo",
                keyColumn: "id",
                keyValue: new Guid("d0a00000-0000-7000-8000-000000000043"));

            migrationBuilder.DeleteData(
                schema: "selecao",
                table: "regras_do_catalogo",
                keyColumn: "id",
                keyValue: new Guid("d0a00000-0000-7000-8000-000000000044"));

            migrationBuilder.DeleteData(
                schema: "selecao",
                table: "regras_do_catalogo",
                keyColumn: "id",
                keyValue: new Guid("d0a00000-0000-7000-8000-000000000045"));

            migrationBuilder.DeleteData(
                schema: "selecao",
                table: "regras_do_catalogo",
                keyColumn: "id",
                keyValue: new Guid("d0a00000-0000-7000-8000-000000000046"));

            migrationBuilder.DeleteData(
                schema: "selecao",
                table: "regras_do_catalogo",
                keyColumn: "id",
                keyValue: new Guid("d0a00000-0000-7000-8000-000000000047"));

            migrationBuilder.DeleteData(
                schema: "selecao",
                table: "regras_do_catalogo",
                keyColumn: "id",
                keyValue: new Guid("d0a00000-0000-7000-8000-000000000048"));

            migrationBuilder.DeleteData(
                schema: "selecao",
                table: "regras_do_catalogo",
                keyColumn: "id",
                keyValue: new Guid("d0a00000-0000-7000-8000-000000000049"));

            migrationBuilder.DeleteData(
                schema: "selecao",
                table: "regras_do_catalogo",
                keyColumn: "id",
                keyValue: new Guid("d0a00000-0000-7000-8000-000000000050"));

            migrationBuilder.DeleteData(
                schema: "selecao",
                table: "regras_do_catalogo",
                keyColumn: "id",
                keyValue: new Guid("d0a00000-0000-7000-8000-000000000051"));

            migrationBuilder.AlterColumn<string>(
                name: "tipo",
                schema: "selecao",
                table: "regras_do_catalogo",
                type: "character varying(48)",
                maxLength: 48,
                nullable: false,
                comment: "Tipo da regra no catálogo. Códigos: REGRA_CALCULO, REGRA_ARREDONDAMENTO, REGRA_ELIMINACAO, REGRA_FADA, CRITERIO_DESEMPATE, CRITERIO_REMANEJAMENTO, REGRA_ORDEM_ALOCACAO, REGRA_ELEGIBILIDADE, REGRA_DISTRIBUICAO_VAGAS, REGRA_AJUSTE_DISTRIBUICAO_VAGAS, REGRA_PRAZO_RECURSO, CONVENCAO_CONTAGEM_PRAZO, REGRA_APURACAO_AVALIACAO, REGRA_PROCEDIMENTO_RECURSO.",
                oldClrType: typeof(string),
                oldType: "character varying(48)",
                oldMaxLength: 48,
                oldComment: "Tipo da regra no catálogo. Códigos: REGRA_CALCULO, REGRA_ARREDONDAMENTO, REGRA_ELIMINACAO, REGRA_FADA, CRITERIO_DESEMPATE, CRITERIO_REMANEJAMENTO, REGRA_ORDEM_ALOCACAO, REGRA_ELEGIBILIDADE, REGRA_DISTRIBUICAO_VAGAS, REGRA_AJUSTE_DISTRIBUICAO_VAGAS, REGRA_PRAZO_RECURSO, CONVENCAO_CONTAGEM_PRAZO, REGRA_APURACAO_AVALIACAO, REGRA_PROCEDIMENTO_RECURSO, REGRA_OCUPACAO_VAGAS, REGRA_QUADRO_REMANEJAMENTO, REGRA_MOMENTO_REMANEJAMENTO.");

            migrationBuilder.AddCheckConstraint(
                name: "ck_regras_do_catalogo_tipo",
                schema: "selecao",
                table: "regras_do_catalogo",
                sql: "tipo IN ('REGRA_CALCULO', 'REGRA_ARREDONDAMENTO', 'REGRA_ELIMINACAO', 'REGRA_FADA', 'CRITERIO_DESEMPATE', 'CRITERIO_REMANEJAMENTO', 'REGRA_ORDEM_ALOCACAO', 'REGRA_ELEGIBILIDADE', 'REGRA_DISTRIBUICAO_VAGAS', 'REGRA_AJUSTE_DISTRIBUICAO_VAGAS', 'REGRA_PRAZO_RECURSO', 'CONVENCAO_CONTAGEM_PRAZO', 'REGRA_APURACAO_AVALIACAO', 'REGRA_PROCEDIMENTO_RECURSO')");
        }
    }
}
