using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class AdicionaCadastroDasBancas : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterTable(
                name: "bancas",
                schema: "selecao",
                comment: "Identifica as bancas do processo seletivo, declaradas numa fase ou numa etapa do edital ou cadastradas pela unidade ao lado de uma declarada.",
                oldComment: "Identifica as bancas do processo seletivo, declaradas numa fase ou numa etapa.");

            migrationBuilder.AddColumn<Guid>(
                name: "banca_de_origem_id",
                schema: "selecao",
                table: "bancas",
                type: "uuid",
                nullable: true,
                comment: "Banca do edital ao lado da qual a unidade cadastrou esta, vazia na banca que o próprio edital declara.");

            migrationBuilder.CreateTable(
                name: "cadastros_das_bancas",
                schema: "selecao",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador da banca a que o cadastro pertence."),
                    processo_seletivo_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Processo seletivo da banca."),
                    nome = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true, comment: "Nome da banca, vazio só na banca do edital encerrada sem ter recebido nome."),
                    local = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true, comment: "Lugar em que a banca trabalha, quando informado."),
                    cadastrada_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true, comment: "Data e hora em que a unidade cadastrou a banca, vazia na banca que o edital declara."),
                    encerrada_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true, comment: "Data e hora do encerramento da banca, vazia enquanto ela não é encerrada."),
                    encerrada_por_emissor = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true, comment: "Emissor da conta de quem encerrou a banca."),
                    encerrada_por_conta_id = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true, comment: "Conta de quem encerrou a banca."),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false, comment: "Versão da linha mantida pelo PostgreSQL para controle de alterações concorrentes."),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, comment: "Data e hora de criação do registro."),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true, comment: "Data e hora da última alteração, quando houver.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_cadastros_das_bancas", x => x.id);
                    table.CheckConstraint("ck_cadastros_das_bancas_encerramento", "num_nonnulls(encerrada_em, encerrada_por_emissor, encerrada_por_conta_id) IN (0, 3)");
                    table.CheckConstraint("ck_cadastros_das_bancas_nome", "btrim(nome) <> ''");
                    table.CheckConstraint("ck_cadastros_das_bancas_sem_nome", "nome IS NOT NULL OR (cadastrada_em IS NULL AND encerrada_em IS NOT NULL)");
                    table.ForeignKey(
                        name: "fk_cadastros_das_bancas_banca",
                        columns: x => new { x.id, x.processo_seletivo_id },
                        principalSchema: "selecao",
                        principalTable: "bancas",
                        principalColumns: new[] { "id", "processo_seletivo_id" },
                        onDelete: ReferentialAction.Restrict);
                },
                comment: "O que a unidade mantém de cada banca sem retificar o edital; a linha não é apagada, e o encerramento gravado não muda.");

            migrationBuilder.CreateTable(
                name: "escolhas_de_lista_conferencia",
                schema: "selecao",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador da escolha."),
                    processo_seletivo_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Processo seletivo a que a análise pertence."),
                    banca_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Primeira banca que o edital declara para a análise, que a identifica."),
                    numero = table.Column<int>(type: "integer", nullable: false, comment: "Ordem da escolha entre as da mesma análise, a partir de 1."),
                    lista_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Lista do cadastro que deu origem à cópia, sem chave estrangeira porque é de outro módulo."),
                    lista_codigo = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false, comment: "Código da lista, no momento da escolha."),
                    lista_nome = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false, comment: "Nome da lista, no momento da escolha."),
                    escolhida_por_emissor = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false, comment: "Emissor da conta de quem escolheu."),
                    escolhida_por_conta_id = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false, comment: "Conta de quem escolheu."),
                    escolhida_por_nome = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true, comment: "Nome de quem escolheu, no momento da escolha, quando informado."),
                    escolhida_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, comment: "Data e hora da escolha.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_escolhas_de_lista_conferencia", x => x.id);
                    table.CheckConstraint("ck_escolhas_de_lista_conferencia_numero", "numero >= 1");
                    table.ForeignKey(
                        name: "fk_escolhas_de_lista_conferencia_banca",
                        columns: x => new { x.banca_id, x.processo_seletivo_id },
                        principalSchema: "selecao",
                        principalTable: "bancas",
                        principalColumns: new[] { "id", "processo_seletivo_id" },
                        onDelete: ReferentialAction.Restrict);
                },
                comment: "Escolhas, pela unidade, da lista de conferência de cada análise; vale a de maior número, e nenhuma é alterada nem apagada.");

            migrationBuilder.CreateTable(
                name: "parametros_da_entrevista",
                schema: "selecao",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador da definição."),
                    processo_seletivo_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Processo seletivo a que a análise pertence."),
                    banca_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Primeira banca que o edital declara para a análise, que a identifica."),
                    numero = table.Column<int>(type: "integer", nullable: false, comment: "Ordem da definição entre as da mesma análise, a partir de 1."),
                    duracao_em_minutos = table.Column<int>(type: "integer", nullable: false, comment: "Duração de cada entrevista, em minutos."),
                    tolerancia_de_atraso_da_pessoa_candidata_em_minutos = table.Column<int>(type: "integer", nullable: true, comment: "Atraso tolerado da pessoa candidata, em minutos, quando a unidade definiu."),
                    tolerancia_de_atraso_da_banca_em_minutos = table.Column<int>(type: "integer", nullable: true, comment: "Atraso tolerado da banca, em minutos, quando a unidade definiu."),
                    antecedencia_minima_de_aviso_em_horas = table.Column<int>(type: "integer", nullable: true, comment: "Antecedência mínima do aviso da entrevista, em horas inteiras, quando a unidade definiu."),
                    definida_por_emissor = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false, comment: "Emissor da conta de quem definiu."),
                    definida_por_conta_id = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false, comment: "Conta de quem definiu."),
                    definida_por_nome = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true, comment: "Nome de quem definiu, no momento da definição, quando informado."),
                    definida_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, comment: "Data e hora da definição.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_parametros_da_entrevista", x => x.id);
                    table.CheckConstraint("ck_parametros_da_entrevista_antecedencia", "antecedencia_minima_de_aviso_em_horas >= 0");
                    table.CheckConstraint("ck_parametros_da_entrevista_duracao", "duracao_em_minutos >= 1");
                    table.CheckConstraint("ck_parametros_da_entrevista_numero", "numero >= 1");
                    table.CheckConstraint("ck_parametros_da_entrevista_tolerancia_da_banca", "tolerancia_de_atraso_da_banca_em_minutos >= 0");
                    table.CheckConstraint("ck_parametros_da_entrevista_tolerancia_da_pessoa_candidata", "tolerancia_de_atraso_da_pessoa_candidata_em_minutos >= 0");
                    table.ForeignKey(
                        name: "fk_parametros_da_entrevista_banca",
                        columns: x => new { x.banca_id, x.processo_seletivo_id },
                        principalSchema: "selecao",
                        principalTable: "bancas",
                        principalColumns: new[] { "id", "processo_seletivo_id" },
                        onDelete: ReferentialAction.Restrict);
                },
                comment: "Definições, pela unidade, dos parâmetros das entrevistas de uma análise; vale a de maior número, e nenhuma é alterada nem apagada.");

            migrationBuilder.CreateTable(
                name: "alteracoes_da_banca",
                schema: "selecao",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador da mudança."),
                    banca_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Banca cujo cadastro mudou."),
                    dado = table.Column<string>(type: "text", nullable: false, comment: "Dado do cadastro que mudou. Códigos: NOME, LOCAL, PERIODOS_DE_TRABALHO."),
                    valor_anterior = table.Column<string>(type: "text", nullable: true, comment: "Valor de antes da mudança, vazio quando o dado não estava informado."),
                    valor_novo = table.Column<string>(type: "text", nullable: true, comment: "Valor de depois da mudança, vazio quando a unidade retirou o dado."),
                    feita_por_emissor = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false, comment: "Emissor da conta de quem fez a mudança."),
                    feita_por_conta_id = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false, comment: "Conta de quem fez a mudança."),
                    feita_por_nome = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true, comment: "Nome de quem fez a mudança, naquele momento, quando informado."),
                    feita_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, comment: "Data e hora da mudança.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_alteracoes_da_banca", x => x.id);
                    table.CheckConstraint("ck_alteracoes_da_banca_dado", "dado IN ('NOME', 'LOCAL', 'PERIODOS_DE_TRABALHO')");
                    table.CheckConstraint("ck_alteracoes_da_banca_mudanca", "valor_anterior IS DISTINCT FROM valor_novo");
                    table.ForeignKey(
                        name: "fk_alteracoes_da_banca_cadastro",
                        column: x => x.banca_id,
                        principalSchema: "selecao",
                        principalTable: "cadastros_das_bancas",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                },
                comment: "Mudanças que a unidade fez no cadastro de cada banca, uma linha por dado mudado; nenhuma é alterada nem apagada.");

            migrationBuilder.CreateTable(
                name: "periodos_de_trabalho_da_banca",
                schema: "selecao",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador do período."),
                    banca_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Banca que trabalha no período."),
                    numero_da_chamada = table.Column<int>(type: "integer", nullable: true, comment: "Chamada em que a banca trabalha no período, vazia em fase sem chamadas."),
                    inicia_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, comment: "Início do período de trabalho."),
                    termina_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, comment: "Término do período de trabalho, que não entra nele.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_periodos_de_trabalho_da_banca", x => x.id);
                    table.CheckConstraint("ck_periodos_de_trabalho_da_banca_chamada", "numero_da_chamada >= 1");
                    table.CheckConstraint("ck_periodos_de_trabalho_da_banca_termino", "termina_em > inicia_em");
                    table.ForeignKey(
                        name: "fk_periodos_de_trabalho_da_banca_cadastro",
                        column: x => x.banca_id,
                        principalSchema: "selecao",
                        principalTable: "cadastros_das_bancas",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                },
                comment: "Períodos em que cada banca trabalha, informados pela unidade; dois da mesma banca não coincidem nem em parte.");

            migrationBuilder.CreateTable(
                name: "itens_da_escolha_de_lista",
                schema: "selecao",
                columns: table => new
                {
                    escolha_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Escolha a que o item pertence."),
                    posicao = table.Column<int>(type: "integer", nullable: false, comment: "Posição do item na lista, a partir de 1."),
                    chave = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false, comment: "Chave do item na lista."),
                    texto = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false, comment: "Texto do item, no momento da escolha.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_itens_da_escolha_de_lista", x => new { x.escolha_id, x.posicao });
                    table.ForeignKey(
                        name: "fk_itens_da_escolha_de_lista_escolha",
                        column: x => x.escolha_id,
                        principalSchema: "selecao",
                        principalTable: "escolhas_de_lista_conferencia",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                },
                comment: "Cópia dos itens da lista escolhida, na ordem do cadastro. Só recebe inclusão.");

            migrationBuilder.CreateIndex(
                name: "ix_bancas_banca_de_origem",
                schema: "selecao",
                table: "bancas",
                columns: new[] { "banca_de_origem_id", "processo_seletivo_id", "lugar" });

            migrationBuilder.AddCheckConstraint(
                name: "ck_bancas_banca_de_origem",
                schema: "selecao",
                table: "bancas",
                sql: "banca_de_origem_id <> id");

            migrationBuilder.CreateIndex(
                name: "ix_alteracoes_da_banca_banca_feita_em",
                schema: "selecao",
                table: "alteracoes_da_banca",
                columns: new[] { "banca_id", "feita_em" });

            migrationBuilder.CreateIndex(
                name: "ix_cadastros_das_bancas_banca_processo",
                schema: "selecao",
                table: "cadastros_das_bancas",
                columns: new[] { "id", "processo_seletivo_id" });

            migrationBuilder.CreateIndex(
                name: "ix_cadastros_das_bancas_processo",
                schema: "selecao",
                table: "cadastros_das_bancas",
                column: "processo_seletivo_id");

            migrationBuilder.CreateIndex(
                name: "ix_escolhas_de_lista_conferencia_banca_processo",
                schema: "selecao",
                table: "escolhas_de_lista_conferencia",
                columns: new[] { "banca_id", "processo_seletivo_id" });

            migrationBuilder.CreateIndex(
                name: "ux_escolhas_de_lista_conferencia_banca_numero",
                schema: "selecao",
                table: "escolhas_de_lista_conferencia",
                columns: new[] { "banca_id", "numero" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_itens_da_escolha_de_lista_chave",
                schema: "selecao",
                table: "itens_da_escolha_de_lista",
                columns: new[] { "escolha_id", "chave" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_parametros_da_entrevista_banca_processo",
                schema: "selecao",
                table: "parametros_da_entrevista",
                columns: new[] { "banca_id", "processo_seletivo_id" });

            migrationBuilder.CreateIndex(
                name: "ux_parametros_da_entrevista_banca_numero",
                schema: "selecao",
                table: "parametros_da_entrevista",
                columns: new[] { "banca_id", "numero" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_periodos_de_trabalho_da_banca_banca_chamada",
                schema: "selecao",
                table: "periodos_de_trabalho_da_banca",
                columns: new[] { "banca_id", "numero_da_chamada", "inicia_em" });

            migrationBuilder.AddForeignKey(
                name: "fk_bancas_banca_de_origem",
                schema: "selecao",
                table: "bancas",
                columns: new[] { "banca_de_origem_id", "processo_seletivo_id", "lugar" },
                principalSchema: "selecao",
                principalTable: "bancas",
                principalColumns: new[] { "id", "processo_seletivo_id", "lugar" },
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_bancas_banca_de_origem",
                schema: "selecao",
                table: "bancas");

            migrationBuilder.DropTable(
                name: "alteracoes_da_banca",
                schema: "selecao");

            migrationBuilder.DropTable(
                name: "itens_da_escolha_de_lista",
                schema: "selecao");

            migrationBuilder.DropTable(
                name: "parametros_da_entrevista",
                schema: "selecao");

            migrationBuilder.DropTable(
                name: "periodos_de_trabalho_da_banca",
                schema: "selecao");

            migrationBuilder.DropTable(
                name: "escolhas_de_lista_conferencia",
                schema: "selecao");

            migrationBuilder.DropTable(
                name: "cadastros_das_bancas",
                schema: "selecao");

            migrationBuilder.DropIndex(
                name: "ix_bancas_banca_de_origem",
                schema: "selecao",
                table: "bancas");

            migrationBuilder.DropCheckConstraint(
                name: "ck_bancas_banca_de_origem",
                schema: "selecao",
                table: "bancas");

            migrationBuilder.DropColumn(
                name: "banca_de_origem_id",
                schema: "selecao",
                table: "bancas");

            migrationBuilder.AlterTable(
                name: "bancas",
                schema: "selecao",
                comment: "Identifica as bancas do processo seletivo, declaradas numa fase ou numa etapa.",
                oldComment: "Identifica as bancas do processo seletivo, declaradas numa fase ou numa etapa do edital ou cadastradas pela unidade ao lado de uma declarada.");
        }
    }
}
