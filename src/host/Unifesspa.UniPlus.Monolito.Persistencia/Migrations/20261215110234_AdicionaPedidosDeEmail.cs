using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class AdicionaPedidosDeEmail : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "pedidos_de_email",
                schema: "plataforma",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Referência opaca do pedido de e-mail."),
                    finalidade = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false, comment: "Finalidade do envio."),
                    situacao = table.Column<int>(type: "integer", nullable: false, comment: "Situação do pedido de envio."),
                    criado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, comment: "Instante de criação do pedido."),
                    atualizado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, comment: "Instante da última alteração do pedido."),
                    aceito_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true, comment: "Instante do aceite pelo servidor de e-mail."),
                    falhou_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true, comment: "Instante da falha definitiva do envio."),
                    incerto_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true, comment: "Instante em que o aceite ficou incerto."),
                    reservado_ate = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true, comment: "Limite da reserva para entrega."),
                    envio_iniciado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true, comment: "Instante em que o envio ao relay foi iniciado."),
                    tentativas = table.Column<int>(type: "integer", nullable: false, comment: "Quantidade de tentativas de entrega."),
                    conteudo_cifrado = table.Column<byte[]>(type: "bytea", nullable: true, comment: "Conteúdo cifrado do pedido, removido após o aceite ou o prazo de guarda.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_pedidos_de_email", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_pedidos_de_email_situacao_atualizado_em",
                schema: "plataforma",
                table: "pedidos_de_email",
                columns: new[] { "situacao", "atualizado_em" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "pedidos_de_email",
                schema: "plataforma");
        }
    }
}
