using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class IgualaTamanhoDasCopiasAoCadastroDeOrigem : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "recurso_nome",
                schema: "selecao",
                table: "recursos_ofertados",
                type: "character varying(200)",
                maxLength: 200,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(300)",
                oldMaxLength: 300);

            migrationBuilder.AlterColumn<string>(
                name: "oferta_cidade_do_local",
                schema: "ingresso",
                table: "matriculas",
                type: "character varying(150)",
                maxLength: 150,
                nullable: false,
                comment: "Cidade do local da oferta, copiada da convocação que originou a matrícula.",
                oldClrType: typeof(string),
                oldType: "character varying(250)",
                oldMaxLength: 250,
                oldComment: "Cidade do local da oferta, copiada da convocação que originou a matrícula.");

            migrationBuilder.AlterColumn<string>(
                name: "tipo_documento_codigo",
                schema: "selecao",
                table: "historicos_dos_documentos",
                type: "character varying(50)",
                maxLength: 50,
                nullable: false,
                comment: "Código do tipo copiado do documento ao registrar a ação, para identificá-lo mesmo após mudanças na exigência.",
                oldClrType: typeof(string),
                oldType: "character varying(60)",
                oldMaxLength: 60,
                oldComment: "Código do tipo copiado do documento ao registrar a ação, para identificá-lo mesmo após mudanças na exigência.");

            migrationBuilder.AlterColumn<string>(
                name: "tipo_documento_codigo",
                schema: "selecao",
                table: "documentos_exigidos",
                type: "character varying(50)",
                maxLength: 50,
                nullable: false,
                comment: "Código do tipo de documento, copiado do catálogo ao gravar a exigência.",
                oldClrType: typeof(string),
                oldType: "character varying(60)",
                oldMaxLength: 60,
                oldComment: "Código do tipo de documento, copiado do catálogo ao gravar a exigência.");

            migrationBuilder.AlterColumn<string>(
                name: "tipo_documento_categoria",
                schema: "selecao",
                table: "documentos_exigidos",
                type: "character varying(50)",
                maxLength: 50,
                nullable: false,
                comment: "Categoria do tipo de documento, copiada do catálogo ao gravar a exigência.",
                oldClrType: typeof(string),
                oldType: "character varying(60)",
                oldMaxLength: 60,
                oldComment: "Categoria do tipo de documento, copiada do catálogo ao gravar a exigência.");

            migrationBuilder.AlterColumn<string>(
                name: "tipo_deficiencia_nome",
                schema: "selecao",
                table: "deficiencias_atendidas",
                type: "character varying(200)",
                maxLength: 200,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(300)",
                oldMaxLength: 300);

            migrationBuilder.AlterColumn<string>(
                name: "classificacao_protecao",
                schema: "selecao",
                table: "dados_dos_formularios",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                comment: "Classificação de proteção do dado coletado.",
                oldClrType: typeof(string),
                oldType: "character varying(30)",
                oldMaxLength: 30,
                oldComment: "Classificação de proteção do dado coletado.");

            migrationBuilder.AlterColumn<string>(
                name: "oferta_cidade_do_local",
                schema: "ingresso",
                table: "convocacoes",
                type: "character varying(150)",
                maxLength: 150,
                nullable: false,
                comment: "Cidade do local da oferta, copiada da oferta congelada na versão do processo seletivo que a chamada segue, na criação da convocação.",
                oldClrType: typeof(string),
                oldType: "character varying(250)",
                oldMaxLength: 250,
                oldComment: "Cidade do local da oferta, copiada da oferta congelada na versão do processo seletivo que a chamada segue, na criação da convocação.");

            migrationBuilder.AlterColumn<string>(
                name: "oferta_cidade_do_local",
                schema: "selecao",
                table: "configuracoes_de_vagas",
                type: "character varying(150)",
                maxLength: 150,
                nullable: true,
                comment: "Cidade do local da oferta, copiada do cadastro na definição da distribuição e na publicação.",
                oldClrType: typeof(string),
                oldType: "character varying(250)",
                oldMaxLength: 250,
                oldNullable: true,
                oldComment: "Cidade do local da oferta, copiada do cadastro na definição da distribuição e na publicação.");

            migrationBuilder.AlterColumn<string>(
                name: "condicao_nome",
                schema: "selecao",
                table: "condicoes_ofertadas",
                type: "character varying(200)",
                maxLength: 200,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(300)",
                oldMaxLength: 300);

            migrationBuilder.AlterColumn<decimal>(
                name: "peso",
                schema: "selecao",
                table: "areas_do_quadro_de_pesos",
                type: "numeric(4,2)",
                precision: 4,
                scale: 2,
                nullable: false,
                comment: "Peso da área na média do grupo, copiado da resolução de Pesos por Área.",
                oldClrType: typeof(decimal),
                oldType: "numeric(6,4)",
                oldPrecision: 6,
                oldScale: 4,
                oldComment: "Peso da área na média do grupo, copiado da resolução de Pesos por Área.");

            migrationBuilder.AlterColumn<decimal>(
                name: "corte",
                schema: "selecao",
                table: "areas_do_quadro_de_pesos",
                type: "numeric(7,3)",
                precision: 7,
                scale: 3,
                nullable: true,
                comment: "Nota mínima da área (0 a 1000), copiada da resolução de Pesos por Área; nulo quando a área não tem corte.",
                oldClrType: typeof(decimal),
                oldType: "numeric(8,4)",
                oldPrecision: 8,
                oldScale: 4,
                oldNullable: true,
                oldComment: "Nota mínima da área (0 a 1000), copiada da resolução de Pesos por Área; nulo quando a área não tem corte.");

            migrationBuilder.AlterColumn<string>(
                name: "tipo_documento_codigo",
                schema: "selecao",
                table: "apresentacoes_de_documento",
                type: "character varying(50)",
                maxLength: 50,
                nullable: false,
                comment: "Código copiado da exigência ao criar o documento, para que o histórico e a leitura não dependam da versão.",
                oldClrType: typeof(string),
                oldType: "character varying(60)",
                oldMaxLength: 60,
                oldComment: "Código copiado da exigência ao criar o documento, para que o histórico e a leitura não dependam da versão.");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "recurso_nome",
                schema: "selecao",
                table: "recursos_ofertados",
                type: "character varying(300)",
                maxLength: 300,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(200)",
                oldMaxLength: 200);

            migrationBuilder.AlterColumn<string>(
                name: "oferta_cidade_do_local",
                schema: "ingresso",
                table: "matriculas",
                type: "character varying(250)",
                maxLength: 250,
                nullable: false,
                comment: "Cidade do local da oferta, copiada da convocação que originou a matrícula.",
                oldClrType: typeof(string),
                oldType: "character varying(150)",
                oldMaxLength: 150,
                oldComment: "Cidade do local da oferta, copiada da convocação que originou a matrícula.");

            migrationBuilder.AlterColumn<string>(
                name: "tipo_documento_codigo",
                schema: "selecao",
                table: "historicos_dos_documentos",
                type: "character varying(60)",
                maxLength: 60,
                nullable: false,
                comment: "Código do tipo copiado do documento ao registrar a ação, para identificá-lo mesmo após mudanças na exigência.",
                oldClrType: typeof(string),
                oldType: "character varying(50)",
                oldMaxLength: 50,
                oldComment: "Código do tipo copiado do documento ao registrar a ação, para identificá-lo mesmo após mudanças na exigência.");

            migrationBuilder.AlterColumn<string>(
                name: "tipo_documento_codigo",
                schema: "selecao",
                table: "documentos_exigidos",
                type: "character varying(60)",
                maxLength: 60,
                nullable: false,
                comment: "Código do tipo de documento, copiado do catálogo ao gravar a exigência.",
                oldClrType: typeof(string),
                oldType: "character varying(50)",
                oldMaxLength: 50,
                oldComment: "Código do tipo de documento, copiado do catálogo ao gravar a exigência.");

            migrationBuilder.AlterColumn<string>(
                name: "tipo_documento_categoria",
                schema: "selecao",
                table: "documentos_exigidos",
                type: "character varying(60)",
                maxLength: 60,
                nullable: false,
                comment: "Categoria do tipo de documento, copiada do catálogo ao gravar a exigência.",
                oldClrType: typeof(string),
                oldType: "character varying(50)",
                oldMaxLength: 50,
                oldComment: "Categoria do tipo de documento, copiada do catálogo ao gravar a exigência.");

            migrationBuilder.AlterColumn<string>(
                name: "tipo_deficiencia_nome",
                schema: "selecao",
                table: "deficiencias_atendidas",
                type: "character varying(300)",
                maxLength: 300,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(200)",
                oldMaxLength: 200);

            migrationBuilder.AlterColumn<string>(
                name: "classificacao_protecao",
                schema: "selecao",
                table: "dados_dos_formularios",
                type: "character varying(30)",
                maxLength: 30,
                nullable: false,
                comment: "Classificação de proteção do dado coletado.",
                oldClrType: typeof(string),
                oldType: "character varying(20)",
                oldMaxLength: 20,
                oldComment: "Classificação de proteção do dado coletado.");

            migrationBuilder.AlterColumn<string>(
                name: "oferta_cidade_do_local",
                schema: "ingresso",
                table: "convocacoes",
                type: "character varying(250)",
                maxLength: 250,
                nullable: false,
                comment: "Cidade do local da oferta, copiada da oferta congelada na versão do processo seletivo que a chamada segue, na criação da convocação.",
                oldClrType: typeof(string),
                oldType: "character varying(150)",
                oldMaxLength: 150,
                oldComment: "Cidade do local da oferta, copiada da oferta congelada na versão do processo seletivo que a chamada segue, na criação da convocação.");

            migrationBuilder.AlterColumn<string>(
                name: "oferta_cidade_do_local",
                schema: "selecao",
                table: "configuracoes_de_vagas",
                type: "character varying(250)",
                maxLength: 250,
                nullable: true,
                comment: "Cidade do local da oferta, copiada do cadastro na definição da distribuição e na publicação.",
                oldClrType: typeof(string),
                oldType: "character varying(150)",
                oldMaxLength: 150,
                oldNullable: true,
                oldComment: "Cidade do local da oferta, copiada do cadastro na definição da distribuição e na publicação.");

            migrationBuilder.AlterColumn<string>(
                name: "condicao_nome",
                schema: "selecao",
                table: "condicoes_ofertadas",
                type: "character varying(300)",
                maxLength: 300,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(200)",
                oldMaxLength: 200);

            migrationBuilder.AlterColumn<decimal>(
                name: "peso",
                schema: "selecao",
                table: "areas_do_quadro_de_pesos",
                type: "numeric(6,4)",
                precision: 6,
                scale: 4,
                nullable: false,
                comment: "Peso da área na média do grupo, copiado da resolução de Pesos por Área.",
                oldClrType: typeof(decimal),
                oldType: "numeric(4,2)",
                oldPrecision: 4,
                oldScale: 2,
                oldComment: "Peso da área na média do grupo, copiado da resolução de Pesos por Área.");

            migrationBuilder.AlterColumn<decimal>(
                name: "corte",
                schema: "selecao",
                table: "areas_do_quadro_de_pesos",
                type: "numeric(8,4)",
                precision: 8,
                scale: 4,
                nullable: true,
                comment: "Nota mínima da área (0 a 1000), copiada da resolução de Pesos por Área; nulo quando a área não tem corte.",
                oldClrType: typeof(decimal),
                oldType: "numeric(7,3)",
                oldPrecision: 7,
                oldScale: 3,
                oldNullable: true,
                oldComment: "Nota mínima da área (0 a 1000), copiada da resolução de Pesos por Área; nulo quando a área não tem corte.");

            migrationBuilder.AlterColumn<string>(
                name: "tipo_documento_codigo",
                schema: "selecao",
                table: "apresentacoes_de_documento",
                type: "character varying(60)",
                maxLength: 60,
                nullable: false,
                comment: "Código copiado da exigência ao criar o documento, para que o histórico e a leitura não dependam da versão.",
                oldClrType: typeof(string),
                oldType: "character varying(50)",
                oldMaxLength: 50,
                oldComment: "Código copiado da exigência ao criar o documento, para que o histórico e a leitura não dependam da versão.");
        }
    }
}
