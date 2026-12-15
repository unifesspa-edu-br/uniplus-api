using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class TornaOpcionalOTotalHistoricoDeInscritosSemLinha : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterTable(
                name: "importacoes_de_notas_do_enem",
                schema: "selecao",
                comment: "Uma importação do retorno do INEP para um processo, uma etapa e uma edição do ENEM. Os registros não são alterados ou excluídos; vale a última importação de cada inscrição. Do arquivo, guarda-se apenas o resumo do conteúdo.",
                oldComment: "Uma importação do retorno do INEP para um processo, uma etapa e uma edição do ENEM. Os registros não são alterados ou excluídos; vale por inteiro o lote mais recente para esses dados. Do arquivo, guarda-se apenas o resumo do conteúdo.");

            migrationBuilder.AlterColumn<int>(
                name: "total_de_inscritos_sem_linha",
                schema: "selecao",
                table: "importacoes_de_notas_do_enem",
                type: "integer",
                nullable: true,
                comment: "Quantidade histórica de inscritos sem linha no arquivo; não é calculada nas novas importações.",
                oldClrType: typeof(int),
                oldType: "integer",
                oldComment: "Quantidade de inscritos sem linha correspondente no arquivo.");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterTable(
                name: "importacoes_de_notas_do_enem",
                schema: "selecao",
                comment: "Uma importação do retorno do INEP para um processo, uma etapa e uma edição do ENEM. Os registros não são alterados ou excluídos; vale por inteiro o lote mais recente para esses dados. Do arquivo, guarda-se apenas o resumo do conteúdo.",
                oldComment: "Uma importação do retorno do INEP para um processo, uma etapa e uma edição do ENEM. Os registros não são alterados ou excluídos; vale a última importação de cada inscrição. Do arquivo, guarda-se apenas o resumo do conteúdo.");

            migrationBuilder.AlterColumn<int>(
                name: "total_de_inscritos_sem_linha",
                schema: "selecao",
                table: "importacoes_de_notas_do_enem",
                type: "integer",
                nullable: false,
                defaultValue: 0,
                comment: "Quantidade de inscritos sem linha correspondente no arquivo.",
                oldClrType: typeof(int),
                oldType: "integer",
                oldNullable: true,
                oldComment: "Quantidade histórica de inscritos sem linha no arquivo; não é calculada nas novas importações.");
        }
    }
}
