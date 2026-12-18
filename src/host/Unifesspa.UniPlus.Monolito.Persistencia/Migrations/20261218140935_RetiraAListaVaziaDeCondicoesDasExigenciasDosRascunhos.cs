using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class RetiraAListaVaziaDeCondicoesDasExigenciasDosRascunhos : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                UPDATE selecao.rascunhos_processos_seletivos AS r
                SET documento = jsonb_set(r.documento, '{documentosExigidos,exigencias}', (
                    SELECT jsonb_agg(
                        CASE WHEN jsonb_typeof(item.valor) = 'object' AND item.valor -> 'condicoes' = '[]'::jsonb
                            THEN item.valor - 'condicoes' ELSE item.valor END ORDER BY item.ordem)
                    FROM jsonb_array_elements(r.documento #> '{documentosExigidos,exigencias}')
                        WITH ORDINALITY AS item(valor, ordem)
                )), revisao = r.revisao + 1
                WHERE EXISTS (
                    SELECT 1 FROM jsonb_array_elements(
                        CASE WHEN jsonb_typeof(r.documento #> '{documentosExigidos,exigencias}') = 'array'
                            THEN r.documento #> '{documentosExigidos,exigencias}' ELSE '[]'::jsonb END
                    ) AS item(valor)
                    WHERE jsonb_typeof(item.valor) = 'object' AND item.valor -> 'condicoes' = '[]'::jsonb
                );
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {

        }
    }
}
