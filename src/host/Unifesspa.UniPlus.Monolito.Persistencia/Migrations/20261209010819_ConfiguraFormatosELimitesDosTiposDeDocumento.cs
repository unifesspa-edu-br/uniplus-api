using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class ConfiguraFormatosELimitesDosTiposDeDocumento : Migration
    {
        private const string PreencherDados = """
            UPDATE configuracao.tipos_de_documento
            SET tamanho_maximo_bytes = COALESCE(tamanho_maximo_bytes, CASE
                WHEN codigo IN ('FOTO_3X4', 'FOTO_FRENTE', 'FOTO_PERFIL_DIREITO', 'FOTO_PERFIL_ESQUERDO') THEN 20
                ELSE 10 END) * 1048576;
            UPDATE configuracao.tipos_de_documento
            SET formatos_aceitos = CASE
                WHEN codigo IN ('FOTO_3X4', 'FOTO_FRENTE', 'FOTO_PERFIL_DIREITO', 'FOTO_PERFIL_ESQUERDO') THEN 'JPEG,PNG'
                ELSE 'PDF' END
            WHERE formatos_aceitos IS NULL OR regexp_replace(formatos_aceitos, '[[:space:]]', '', 'g') = '';
            """;

        private const string ValidarFormatos = """
            DO $$
            DECLARE quantidade bigint;
            BEGIN
                SELECT count(*) INTO quantidade FROM configuracao.tipos_de_documento AS tipo
                WHERE EXISTS (
                    SELECT 1 FROM unnest(string_to_array(tipo.formatos_aceitos, ',')) AS item(formato)
                    WHERE upper(regexp_replace(item.formato, '[[:space:]]', '', 'g'))
                        NOT IN ('PDF', 'JPEG', 'JPG', 'PNG', 'DOCX', 'ODT', 'XLSX', 'ODS'));
                IF quantidade > 0 THEN
                    RAISE EXCEPTION '% linhas têm formato fora da lista de formatos aceitos.', quantidade;
                END IF;
            END $$;
            """;

        private const string ConverterFormatos = """
            UPDATE configuracao.tipos_de_documento AS tipo
            SET formatos_aceitos = (
                SELECT string_agg(formato, ',' ORDER BY primeira_posicao)
                FROM (
                    SELECT CASE WHEN normalizado = 'JPG' THEN 'JPEG' ELSE normalizado END AS formato,
                        min(posicao) AS primeira_posicao
                    FROM (
                        SELECT upper(regexp_replace(valor, '[[:space:]]', '', 'g')) AS normalizado, posicao
                        FROM unnest(string_to_array(tipo.formatos_aceitos, ',')) WITH ORDINALITY AS itens(valor, posicao)
                    ) AS formatos
                    GROUP BY CASE WHEN normalizado = 'JPG' THEN 'JPEG' ELSE normalizado END
                ) AS distintos);
            ALTER TABLE configuracao.tipos_de_documento ALTER COLUMN formatos_aceitos TYPE text[]
                USING string_to_array(formatos_aceitos, ',');
            ALTER TABLE configuracao.tipos_de_documento ALTER COLUMN formatos_aceitos SET NOT NULL;
            COMMENT ON COLUMN configuracao.tipos_de_documento.formatos_aceitos IS 'Códigos: PDF, JPEG, PNG, DOCX, ODT, XLSX, ODS.';
            """;

        private const string ReverterDados = """
            DO $$
            BEGIN
                IF EXISTS (SELECT 1 FROM configuracao.tipos_de_documento
                    WHERE tamanho_maximo_bytes % 1048576 <> 0 OR tamanho_maximo_bytes / 1048576 > 2147483647)
                THEN RAISE EXCEPTION 'Há limites que não cabem em MB inteiros no modelo anterior.';
                END IF;
            END $$;
            UPDATE configuracao.tipos_de_documento SET tamanho_maximo_bytes = tamanho_maximo_bytes / 1048576;
            ALTER TABLE configuracao.tipos_de_documento ALTER COLUMN formatos_aceitos DROP NOT NULL;
            ALTER TABLE configuracao.tipos_de_documento ALTER COLUMN formatos_aceitos TYPE character varying(200)
                USING array_to_string(formatos_aceitos, ',');
            COMMENT ON COLUMN configuracao.tipos_de_documento.formatos_aceitos IS NULL;
            """;

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            RemoverRestricoesAntigas(migrationBuilder);
            ConverterTamanhosParaBytes(migrationBuilder);
            migrationBuilder.Sql(PreencherDados);
            migrationBuilder.Sql(ValidarFormatos);
            migrationBuilder.Sql(ConverterFormatos);
            AlterarCamposDoModelo(migrationBuilder);
            migrationBuilder.AddCheckConstraint("ck_tipos_de_documento_tamanho_maximo_bytes_positivo",
                "tipos_de_documento", "tamanho_maximo_bytes > 0", "configuracao");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint("ck_tipos_de_documento_tamanho_maximo_bytes_positivo", "tipos_de_documento", "configuracao");
            migrationBuilder.Sql(ReverterDados);
            ConverterTamanhosParaMegabytes(migrationBuilder);
            ReverterCamposDoModelo(migrationBuilder);
            RestaurarRestricoesAntigas(migrationBuilder);
        }

        private static void RemoverRestricoesAntigas(MigrationBuilder migration)
        {
            migration.DropCheckConstraint("ck_tipos_de_documento_equivalente_diferente_codigo", "tipos_de_documento", "configuracao");
            migration.DropCheckConstraint("ck_tipos_de_documento_tamanho_maximo_mb_positivo", "tipos_de_documento", "configuracao");
            migration.DropColumn("tipo_equivalente", "tipos_de_documento", "configuracao");
        }

        private static void ConverterTamanhosParaBytes(MigrationBuilder migration)
        {
            migration.RenameColumn("tamanho_maximo_mb", "tipos_de_documento", "tamanho_maximo_bytes", "configuracao");
            migration.AlterColumn<long>(name: "tamanho_maximo_bytes", schema: "configuracao", table: "tipos_de_documento",
                type: "bigint", nullable: true, oldClrType: typeof(int), oldType: "integer", oldNullable: true);
            migration.Sql("ALTER TABLE configuracao.tipos_de_documento ALTER COLUMN formatos_aceitos TYPE text;");
        }

        private static void AlterarCamposDoModelo(MigrationBuilder migration)
        {
            migration.AlterColumn<long>(name: "tamanho_maximo_bytes", schema: "configuracao", table: "tipos_de_documento",
                type: "bigint", nullable: false, oldClrType: typeof(long), oldType: "bigint", oldNullable: true);
            migration.AddColumn<bool>(name: "formatos_herdados", schema: "selecao", table: "documentos_exigidos",
                type: "boolean", nullable: false, defaultValue: false, comment: "Se os formatos seguem o padrão do tipo até a publicação.");
            migration.AddColumn<bool>(name: "tamanho_herdado", schema: "selecao", table: "documentos_exigidos",
                type: "boolean", nullable: false, defaultValue: false, comment: "Se o limite de tamanho segue o padrão do tipo até a publicação.");
            AlterarComentarios(migration, false);
        }

        private static void ConverterTamanhosParaMegabytes(MigrationBuilder migration)
        {
            migration.RenameColumn("tamanho_maximo_bytes", "tipos_de_documento", "tamanho_maximo_mb", "configuracao");
            migration.AlterColumn<int>(name: "tamanho_maximo_mb", schema: "configuracao", table: "tipos_de_documento",
                type: "integer", nullable: true, oldClrType: typeof(long), oldType: "bigint");
        }

        private static void ReverterCamposDoModelo(MigrationBuilder migration)
        {
            migration.DropColumn("formatos_herdados", "documentos_exigidos", "selecao");
            migration.DropColumn("tamanho_herdado", "documentos_exigidos", "selecao");
            migration.AddColumn<string>(name: "tipo_equivalente", schema: "configuracao", table: "tipos_de_documento",
                type: "character varying(50)", maxLength: 50, nullable: true);
            AlterarComentarios(migration, true);
        }

        private static void AlterarComentarios(MigrationBuilder migration, bool reverter)
        {
            const string codigos = "Códigos: PENDENTE, SOLICITADA, APROVADA, AJUSTE_RECOMENDADO, DEVOLVIDA.";
            const string descricao = "Situação da análise.";
            migration.AlterColumn<string>(name: "protecao_situacao", schema: "configuracao", table: "tipos_de_documento",
                type: "character varying(20)", maxLength: 20, nullable: false, comment: reverter ? null : codigos,
                oldClrType: typeof(string), oldType: "character varying(20)", oldMaxLength: 20, oldComment: reverter ? codigos : null);
            migration.AlterColumn<string>(name: "protecao_situacao", schema: "configuracao", table: "dados_do_candidato",
                type: "character varying(20)", maxLength: 20, nullable: false, comment: reverter ? descricao : $"{descricao} {codigos}",
                oldClrType: typeof(string), oldType: "character varying(20)", oldMaxLength: 20, oldComment: reverter ? $"{descricao} {codigos}" : descricao);
        }

        private static void RestaurarRestricoesAntigas(MigrationBuilder migration)
        {
            migration.AddCheckConstraint("ck_tipos_de_documento_equivalente_diferente_codigo", "tipos_de_documento",
                "tipo_equivalente IS NULL OR tipo_equivalente <> codigo", "configuracao");
            migration.AddCheckConstraint("ck_tipos_de_documento_tamanho_maximo_mb_positivo", "tipos_de_documento",
                "tamanho_maximo_mb IS NULL OR tamanho_maximo_mb > 0", "configuracao");
        }
    }
}
