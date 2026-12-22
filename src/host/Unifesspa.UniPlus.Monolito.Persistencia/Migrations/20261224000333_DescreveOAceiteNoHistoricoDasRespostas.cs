using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class DescreveOAceiteNoHistoricoDasRespostas : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "tipo",
                schema: "selecao",
                table: "respostas_da_inscricao",
                type: "character varying(10)",
                maxLength: 10,
                nullable: false,
                comment: "Tipo do valor da resposta. O tipo ENDERECO não é gravado aqui, porque o endereço tem registro próprio, nem o tipo ACEITE, que só existe no histórico. Códigos: SIM_OU_NAO, NUMERO, OPCAO, TEXTO, DATA, ENDERECO, MUNICIPIO, ACEITE.",
                oldClrType: typeof(string),
                oldType: "character varying(10)",
                oldMaxLength: 10,
                oldComment: "Tipo do valor da resposta. O tipo ENDERECO não é gravado aqui, porque o endereço tem registro próprio. Códigos: SIM_OU_NAO, NUMERO, OPCAO, TEXTO, DATA, ENDERECO, MUNICIPIO.");

            migrationBuilder.AlterColumn<string>(
                name: "valor_json",
                schema: "selecao",
                table: "historicos_das_respostas",
                type: "jsonb",
                nullable: true,
                comment: "Valor em jsonb para preservar a estrutura da resposta não cifrada; ausente na remoção ou quando cifrado. No aceite de termo, guarda a versão aceita (versaoId) e o SHA-256 dela (hashVersao).",
                oldClrType: typeof(string),
                oldType: "jsonb",
                oldNullable: true,
                oldComment: "Valor em jsonb para preservar a estrutura da resposta não cifrada; ausente na remoção ou quando cifrado.");

            migrationBuilder.AlterColumn<string>(
                name: "tipo",
                schema: "selecao",
                table: "historicos_das_respostas",
                type: "character varying(10)",
                maxLength: 10,
                nullable: false,
                comment: "Tipo do valor copiado da resposta no envio: SIM_OU_NAO, NUMERO, OPCAO, TEXTO, DATA, ENDERECO ou MUNICIPIO. ACEITE registra o aceite de um termo e só existe no histórico. Códigos: SIM_OU_NAO, NUMERO, OPCAO, TEXTO, DATA, ENDERECO, MUNICIPIO, ACEITE.",
                oldClrType: typeof(string),
                oldType: "character varying(10)",
                oldMaxLength: 10,
                oldComment: "Tipo do valor copiado da resposta no envio: SIM_OU_NAO, NUMERO, OPCAO, TEXTO, DATA, ENDERECO ou MUNICIPIO. Códigos: SIM_OU_NAO, NUMERO, OPCAO, TEXTO, DATA, ENDERECO, MUNICIPIO.");

            migrationBuilder.AlterColumn<string>(
                name: "dado_codigo",
                schema: "selecao",
                table: "historicos_das_respostas",
                type: "text",
                nullable: false,
                comment: "Código do dado definido no formulário que identifica a pergunta respondida, copiado ao registrar a ação. No aceite de termo, é o código do termo no formulário.",
                oldClrType: typeof(string),
                oldType: "text",
                oldComment: "Código do dado definido no formulário que identifica a pergunta respondida, copiado ao registrar a ação.");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "tipo",
                schema: "selecao",
                table: "respostas_da_inscricao",
                type: "character varying(10)",
                maxLength: 10,
                nullable: false,
                comment: "Tipo do valor da resposta. O tipo ENDERECO não é gravado aqui, porque o endereço tem registro próprio. Códigos: SIM_OU_NAO, NUMERO, OPCAO, TEXTO, DATA, ENDERECO, MUNICIPIO.",
                oldClrType: typeof(string),
                oldType: "character varying(10)",
                oldMaxLength: 10,
                oldComment: "Tipo do valor da resposta. O tipo ENDERECO não é gravado aqui, porque o endereço tem registro próprio, nem o tipo ACEITE, que só existe no histórico. Códigos: SIM_OU_NAO, NUMERO, OPCAO, TEXTO, DATA, ENDERECO, MUNICIPIO, ACEITE.");

            migrationBuilder.AlterColumn<string>(
                name: "valor_json",
                schema: "selecao",
                table: "historicos_das_respostas",
                type: "jsonb",
                nullable: true,
                comment: "Valor em jsonb para preservar a estrutura da resposta não cifrada; ausente na remoção ou quando cifrado.",
                oldClrType: typeof(string),
                oldType: "jsonb",
                oldNullable: true,
                oldComment: "Valor em jsonb para preservar a estrutura da resposta não cifrada; ausente na remoção ou quando cifrado. No aceite de termo, guarda a versão aceita (versaoId) e o SHA-256 dela (hashVersao).");

            migrationBuilder.AlterColumn<string>(
                name: "tipo",
                schema: "selecao",
                table: "historicos_das_respostas",
                type: "character varying(10)",
                maxLength: 10,
                nullable: false,
                comment: "Tipo do valor copiado da resposta no envio: SIM_OU_NAO, NUMERO, OPCAO, TEXTO, DATA, ENDERECO ou MUNICIPIO. Códigos: SIM_OU_NAO, NUMERO, OPCAO, TEXTO, DATA, ENDERECO, MUNICIPIO.",
                oldClrType: typeof(string),
                oldType: "character varying(10)",
                oldMaxLength: 10,
                oldComment: "Tipo do valor copiado da resposta no envio: SIM_OU_NAO, NUMERO, OPCAO, TEXTO, DATA, ENDERECO ou MUNICIPIO. ACEITE registra o aceite de um termo e só existe no histórico. Códigos: SIM_OU_NAO, NUMERO, OPCAO, TEXTO, DATA, ENDERECO, MUNICIPIO, ACEITE.");

            migrationBuilder.AlterColumn<string>(
                name: "dado_codigo",
                schema: "selecao",
                table: "historicos_das_respostas",
                type: "text",
                nullable: false,
                comment: "Código do dado definido no formulário que identifica a pergunta respondida, copiado ao registrar a ação.",
                oldClrType: typeof(string),
                oldType: "text",
                oldComment: "Código do dado definido no formulário que identifica a pergunta respondida, copiado ao registrar a ação. No aceite de termo, é o código do termo no formulário.");
        }
    }
}
