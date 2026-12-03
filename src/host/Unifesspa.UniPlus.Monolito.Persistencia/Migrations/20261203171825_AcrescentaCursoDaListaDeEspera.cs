using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class AcrescentaCursoDaListaDeEspera : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "indica_curso_da_lista_de_espera",
                schema: "selecao",
                table: "processos_seletivos",
                type: "boolean",
                nullable: false,
                defaultValue: false,
                comment: "Indica se o edital pede o curso da lista de espera.");

            migrationBuilder.AddColumn<Guid>(
                name: "oferta_curso_lista_de_espera_id",
                schema: "selecao",
                table: "inscricoes",
                type: "uuid",
                nullable: true,
                comment: "Oferta escolhida para a lista de espera; nulo indica que a pessoa não participa.");

            migrationBuilder.AddColumn<Guid>(
                name: "oferta_curso_lista_de_espera_id",
                schema: "selecao",
                table: "comprovantes_inscricao",
                type: "uuid",
                nullable: true,
                comment: "A oferta indicada para a lista de espera; nulo quando não há participação.");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "indica_curso_da_lista_de_espera",
                schema: "selecao",
                table: "processos_seletivos");

            migrationBuilder.DropColumn(
                name: "oferta_curso_lista_de_espera_id",
                schema: "selecao",
                table: "inscricoes");

            migrationBuilder.DropColumn(
                name: "oferta_curso_lista_de_espera_id",
                schema: "selecao",
                table: "comprovantes_inscricao");
        }
    }
}
