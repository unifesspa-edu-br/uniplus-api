using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class AdicionaListasDeConferencia : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "listas_de_conferencia",
                schema: "configuracao",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador da lista."),
                    codigo = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false, comment: "Código imutável da lista."),
                    nome = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false, comment: "Nome da lista."),
                    descricao = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true, comment: "Descrição da lista."),
                    ativo = table.Column<bool>(type: "boolean", nullable: false, comment: "Indica se a lista está disponível."),
                    created_by = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true, comment: "Identificador do responsável pela criação, quando disponível."),
                    updated_by = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true, comment: "Identificador do responsável pela última alteração, quando disponível."),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, comment: "Data e hora de criação do registro."),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true, comment: "Data e hora da última alteração, quando houver.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_listas_de_conferencia", x => x.id);
                    table.CheckConstraint("ck_listas_de_conferencia_codigo", "codigo ~ '^[A-Z][A-Z0-9]*(_[A-Z0-9]+)*$'");
                },
                comment: "Listas de conferência do cadastro institucional.");

            migrationBuilder.CreateTable(
                name: "itens_da_lista_de_conferencia",
                schema: "configuracao",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador do item."),
                    chave_local = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false, comment: "Chave do item na lista."),
                    texto = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false, comment: "Texto do item."),
                    posicao = table.Column<int>(type: "integer", nullable: false, comment: "Posição do item na lista."),
                    condicoes_declaradas = table.Column<bool>(type: "boolean", nullable: false, comment: "Indica se há declaração de condições."),
                    lista_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador da lista.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_itens_da_lista_de_conferencia", x => x.id);
                    table.CheckConstraint("ck_itens_da_lista_de_conferencia_posicao", "posicao >= 1");
                    table.ForeignKey(
                        name: "fk_itens_da_lista_de_conferencia_lista",
                        column: x => x.lista_id,
                        principalSchema: "configuracao",
                        principalTable: "listas_de_conferencia",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                },
                comment: "Itens da lista de conferência na ordem declarada.");

            migrationBuilder.CreateTable(
                name: "condicoes_do_item_da_lista",
                schema: "configuracao",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador da comparação."),
                    alternativa = table.Column<int>(type: "integer", nullable: false, comment: "Ordem da alternativa, começando em 1."),
                    posicao = table.Column<int>(type: "integer", nullable: false, comment: "Ordem da comparação na alternativa, começando em 1."),
                    codigo_do_dado = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false, comment: "Código do dado usado na comparação."),
                    operador = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, comment: "Operador da comparação. Códigos: IGUAL, ALGUM_DE, MAIOR_IGUAL, MENOR_IGUAL, DIFERENTE, NENHUM_DE."),
                    valor_texto = table.Column<string>(type: "text", nullable: true, comment: "Valor escalar de texto da comparação."),
                    valor_inteiro = table.Column<long>(type: "bigint", nullable: true, comment: "Valor escalar inteiro da comparação."),
                    valor_booleano = table.Column<bool>(type: "boolean", nullable: true, comment: "Valor escalar booleano da comparação."),
                    item_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador do item de conferência.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_condicoes_do_item_da_lista", x => x.id);
                    table.CheckConstraint("ck_condicoes_do_item_da_lista_alternativa", "alternativa >= 1");
                    table.CheckConstraint("ck_condicoes_do_item_da_lista_posicao", "posicao >= 1");
                    table.CheckConstraint("ck_condicoes_do_item_da_lista_valor", "(operador IN ('ALGUM_DE', 'NENHUM_DE') AND num_nonnulls(valor_texto, valor_inteiro, valor_booleano) = 0) OR (operador IN ('IGUAL', 'DIFERENTE', 'MAIOR_IGUAL', 'MENOR_IGUAL') AND num_nonnulls(valor_texto, valor_inteiro, valor_booleano) = 1)");
                    table.ForeignKey(
                        name: "fk_condicoes_do_item_da_lista_item",
                        column: x => x.item_id,
                        principalSchema: "configuracao",
                        principalTable: "itens_da_lista_de_conferencia",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                },
                comment: "Comparações que determinam a aplicação do item de conferência.");

            migrationBuilder.CreateTable(
                name: "valores_da_condicao_da_lista",
                schema: "configuracao",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador do valor da lista."),
                    posicao = table.Column<int>(type: "integer", nullable: false, comment: "Ordem do valor na lista, começando em 1."),
                    texto = table.Column<string>(type: "text", nullable: false, comment: "Texto do valor da lista."),
                    condicao_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador da comparação.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_valores_da_condicao_da_lista", x => x.id);
                    table.CheckConstraint("ck_valores_da_condicao_da_lista_posicao", "posicao >= 1");
                    table.ForeignKey(
                        name: "fk_valores_da_condicao_da_lista_condicao",
                        column: x => x.condicao_id,
                        principalSchema: "configuracao",
                        principalTable: "condicoes_do_item_da_lista",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                },
                comment: "Valores de uma comparação com operando de lista.");

            migrationBuilder.CreateIndex(
                name: "ix_condicoes_do_item_da_lista_item_id",
                schema: "configuracao",
                table: "condicoes_do_item_da_lista",
                column: "item_id");

            migrationBuilder.CreateIndex(
                name: "ux_itens_da_lista_de_conferencia_chave",
                schema: "configuracao",
                table: "itens_da_lista_de_conferencia",
                columns: new[] { "lista_id", "chave_local" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_listas_de_conferencia_codigo",
                schema: "configuracao",
                table: "listas_de_conferencia",
                column: "codigo",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_valores_da_condicao_da_lista_condicao_id",
                schema: "configuracao",
                table: "valores_da_condicao_da_lista",
                column: "condicao_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "valores_da_condicao_da_lista",
                schema: "configuracao");

            migrationBuilder.DropTable(
                name: "condicoes_do_item_da_lista",
                schema: "configuracao");

            migrationBuilder.DropTable(
                name: "itens_da_lista_de_conferencia",
                schema: "configuracao");

            migrationBuilder.DropTable(
                name: "listas_de_conferencia",
                schema: "configuracao");
        }
    }
}
