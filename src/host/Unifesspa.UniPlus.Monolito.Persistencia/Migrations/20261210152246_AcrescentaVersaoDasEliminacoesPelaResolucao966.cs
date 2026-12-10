using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class AcrescentaVersaoDasEliminacoesPelaResolucao966 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "grupo_curso_rotulo",
                schema: "configuracao",
                table: "pesos_por_area_do_enem",
                type: "character varying(60)",
                maxLength: 60,
                nullable: false,
                comment: "Rótulo do grupo de área do ENEM (Anexo I da Resolução nº 966/2026/Consepe), posto pelo sistema a partir do código em grupo_curso.",
                oldClrType: typeof(string),
                oldType: "character varying(60)",
                oldMaxLength: 60,
                oldComment: "Rótulo do grupo de área do ENEM (Anexo I da Resolução nº 805/2024/Consepe), posto pelo sistema a partir do código em grupo_curso.");

            migrationBuilder.AlterColumn<string>(
                name: "grupo_curso",
                schema: "configuracao",
                table: "pesos_por_area_do_enem",
                type: "character varying(30)",
                maxLength: 30,
                nullable: false,
                comment: "Código do grupo de área do ENEM (Anexo I da Resolução nº 966/2026/Consepe), sem abreviação e sem acento, restrito aos quatro grupos pelo CHECK ck_pesos_por_area_do_enem_grupo_curso; com a resolução, forma a chave de negócio da linha. O rótulo fica em grupo_curso_rotulo.",
                oldClrType: typeof(string),
                oldType: "character varying(30)",
                oldMaxLength: 30,
                oldComment: "Código do grupo de área do ENEM (Anexo I da Resolução nº 805/2024/Consepe), sem abreviação e sem acento, restrito aos quatro grupos pelo CHECK ck_pesos_por_area_do_enem_grupo_curso; com a resolução, forma a chave de negócio da linha. O rótulo fica em grupo_curso_rotulo.");

            migrationBuilder.AlterColumn<string>(
                name: "grupo_area_enem_rotulo",
                schema: "configuracao",
                table: "cursos",
                type: "character varying(60)",
                maxLength: 60,
                nullable: true,
                comment: "Rótulo do grupo de área do ENEM (Anexo I da Resolução nº 966/2026/Consepe), posto pelo sistema a partir do código em grupo_area_enem. Nulo quando o curso não declara grupo.",
                oldClrType: typeof(string),
                oldType: "character varying(60)",
                oldMaxLength: 60,
                oldNullable: true,
                oldComment: "Rótulo do grupo de área do ENEM (Anexo I da Resolução nº 805/2024/Consepe), posto pelo sistema a partir do código em grupo_area_enem. Nulo quando o curso não declara grupo.");

            migrationBuilder.AlterColumn<string>(
                name: "grupo_area_enem",
                schema: "configuracao",
                table: "cursos",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true,
                comment: "Código do grupo de área do ENEM (Anexo I da Resolução nº 966/2026/Consepe), sem abreviação e sem acento, restrito aos quatro grupos pelo CHECK ck_cursos_grupo_area_enem. O rótulo fica em grupo_area_enem_rotulo. Nulo quando o curso não declara grupo.",
                oldClrType: typeof(string),
                oldType: "character varying(30)",
                oldMaxLength: 30,
                oldNullable: true,
                oldComment: "Código do grupo de área do ENEM (Anexo I da Resolução nº 805/2024/Consepe), sem abreviação e sem acento, restrito aos quatro grupos pelo CHECK ck_cursos_grupo_area_enem. O rótulo fica em grupo_area_enem_rotulo. Nulo quando o curso não declara grupo.");

            migrationBuilder.AlterColumn<string>(
                name: "rotulo",
                schema: "configuracao",
                table: "areas_dos_pesos_do_enem",
                type: "character varying(100)",
                maxLength: 100,
                nullable: false,
                comment: "Rótulo oficial da área (Anexo I da Resolução nº 966/2026/Consepe), posto pelo sistema a partir do código.",
                oldClrType: typeof(string),
                oldType: "character varying(100)",
                oldMaxLength: 100,
                oldComment: "Rótulo oficial da área (Anexo I da Resolução nº 805/2024/Consepe), posto pelo sistema a partir do código.");

            migrationBuilder.InsertData(
                schema: "selecao",
                table: "regras_do_catalogo",
                columns: new[] { "id", "base_legal", "codigo", "created_at", "declaracao_da_regra", "hash", "invariantes", "tipo", "updated_at", "versao" },
                values: new object[,]
                {
                    { new Guid("d0a00000-0000-7000-8000-000000000040"), "Res. CONSEPE 966/2026, art. 5º e Anexo I (ponto de corte por área do ENEM; Redação = 400)", "ELIMINACAO_CORTE_EM_AREA", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "{}", "a541cec321288d47ff2cd1e44d904d5925fc20f0841d8416af7b7d129beace18", "[\"nota na área < mínimo → elimina\",\"no máximo um corte por área\"]", "REGRA_ELIMINACAO", null, "v2" },
                    { new Guid("d0a00000-0000-7000-8000-000000000041"), "Res. CONSEPE 966/2026, art. 5º (zero em qualquer área elimina)", "ELIMINACAO_ZERO_EM_AREA", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "{}", "dae0ac93c51aec3b827260f94d123bd88c5e5d2ad3c12cff1d4ac0c84c3ab0dd", "[\"nota zero em qualquer área do ENEM → elimina\"]", "REGRA_ELIMINACAO", null, "v2" }
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                schema: "selecao",
                table: "regras_do_catalogo",
                keyColumn: "id",
                keyValue: new Guid("d0a00000-0000-7000-8000-000000000040"));

            migrationBuilder.DeleteData(
                schema: "selecao",
                table: "regras_do_catalogo",
                keyColumn: "id",
                keyValue: new Guid("d0a00000-0000-7000-8000-000000000041"));

            migrationBuilder.AlterColumn<string>(
                name: "grupo_curso_rotulo",
                schema: "configuracao",
                table: "pesos_por_area_do_enem",
                type: "character varying(60)",
                maxLength: 60,
                nullable: false,
                comment: "Rótulo do grupo de área do ENEM (Anexo I da Resolução nº 805/2024/Consepe), posto pelo sistema a partir do código em grupo_curso.",
                oldClrType: typeof(string),
                oldType: "character varying(60)",
                oldMaxLength: 60,
                oldComment: "Rótulo do grupo de área do ENEM (Anexo I da Resolução nº 966/2026/Consepe), posto pelo sistema a partir do código em grupo_curso.");

            migrationBuilder.AlterColumn<string>(
                name: "grupo_curso",
                schema: "configuracao",
                table: "pesos_por_area_do_enem",
                type: "character varying(30)",
                maxLength: 30,
                nullable: false,
                comment: "Código do grupo de área do ENEM (Anexo I da Resolução nº 805/2024/Consepe), sem abreviação e sem acento, restrito aos quatro grupos pelo CHECK ck_pesos_por_area_do_enem_grupo_curso; com a resolução, forma a chave de negócio da linha. O rótulo fica em grupo_curso_rotulo.",
                oldClrType: typeof(string),
                oldType: "character varying(30)",
                oldMaxLength: 30,
                oldComment: "Código do grupo de área do ENEM (Anexo I da Resolução nº 966/2026/Consepe), sem abreviação e sem acento, restrito aos quatro grupos pelo CHECK ck_pesos_por_area_do_enem_grupo_curso; com a resolução, forma a chave de negócio da linha. O rótulo fica em grupo_curso_rotulo.");

            migrationBuilder.AlterColumn<string>(
                name: "grupo_area_enem_rotulo",
                schema: "configuracao",
                table: "cursos",
                type: "character varying(60)",
                maxLength: 60,
                nullable: true,
                comment: "Rótulo do grupo de área do ENEM (Anexo I da Resolução nº 805/2024/Consepe), posto pelo sistema a partir do código em grupo_area_enem. Nulo quando o curso não declara grupo.",
                oldClrType: typeof(string),
                oldType: "character varying(60)",
                oldMaxLength: 60,
                oldNullable: true,
                oldComment: "Rótulo do grupo de área do ENEM (Anexo I da Resolução nº 966/2026/Consepe), posto pelo sistema a partir do código em grupo_area_enem. Nulo quando o curso não declara grupo.");

            migrationBuilder.AlterColumn<string>(
                name: "grupo_area_enem",
                schema: "configuracao",
                table: "cursos",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true,
                comment: "Código do grupo de área do ENEM (Anexo I da Resolução nº 805/2024/Consepe), sem abreviação e sem acento, restrito aos quatro grupos pelo CHECK ck_cursos_grupo_area_enem. O rótulo fica em grupo_area_enem_rotulo. Nulo quando o curso não declara grupo.",
                oldClrType: typeof(string),
                oldType: "character varying(30)",
                oldMaxLength: 30,
                oldNullable: true,
                oldComment: "Código do grupo de área do ENEM (Anexo I da Resolução nº 966/2026/Consepe), sem abreviação e sem acento, restrito aos quatro grupos pelo CHECK ck_cursos_grupo_area_enem. O rótulo fica em grupo_area_enem_rotulo. Nulo quando o curso não declara grupo.");

            migrationBuilder.AlterColumn<string>(
                name: "rotulo",
                schema: "configuracao",
                table: "areas_dos_pesos_do_enem",
                type: "character varying(100)",
                maxLength: 100,
                nullable: false,
                comment: "Rótulo oficial da área (Anexo I da Resolução nº 805/2024/Consepe), posto pelo sistema a partir do código.",
                oldClrType: typeof(string),
                oldType: "character varying(100)",
                oldMaxLength: 100,
                oldComment: "Rótulo oficial da área (Anexo I da Resolução nº 966/2026/Consepe), posto pelo sistema a partir do código.");
        }
    }
}
