using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations;

public partial class ExplicaOpcoesDeIdentidadeDeGeneroEOrientacaoSexual : Migration
{
    private const string Orientacoes = """
        ('IDENTIDADE_GENERO', 'PESSOA_CIS', 'Pessoa que nasceu com sexo biológico feminino e se identifica como mulher, ou que nasceu com sexo biológico masculino e se identifica como homem.'),
        ('IDENTIDADE_GENERO', 'PESSOA_TRANSGENERO', 'Pessoa cuja identidade de gênero difere, em diversos graus, do sexo biológico.'),
        ('IDENTIDADE_GENERO', 'TRAVESTI', 'Pessoa do sexo masculino que usa roupas e adota formas de expressão de gênero feminino, mas que não necessariamente deseja mudar suas características primárias.'),
        ('IDENTIDADE_GENERO', 'TRANSEXUAL', 'Pessoa que busca ou passa por uma transição social, que pode incluir tratamentos hormonais ou cirúrgicos, a fim de se assemelhar à sua identidade de gênero.'),
        ('IDENTIDADE_GENERO', 'PESSOA_NAO_BINARIA', 'Pessoa que não se reconhece nem como homem, nem como mulher.'),
        ('ORIENTACAO_SEXUAL', 'HETEROSSEXUAL', 'Pessoa que se sente atraída e se relaciona com pessoas do sexo oposto.'),
        ('ORIENTACAO_SEXUAL', 'HOMOSSEXUAL', 'Pessoa que se sente atraída e se relaciona com pessoas do mesmo sexo.'),
        ('ORIENTACAO_SEXUAL', 'BISSEXUAL', 'Pessoa que se sente atraída e se relaciona com pessoas de ambos os sexos.'),
        ('ORIENTACAO_SEXUAL', 'ASSEXUAL', 'Pessoa que não se sente atraída ou não se relaciona sexualmente.'),
        ('ORIENTACAO_SEXUAL', 'PANSEXUAL', 'Pessoa que se sente atraída e se relaciona com pessoas, independentemente do sexo ou da identidade de gênero.')
        """;

    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql($"""
            UPDATE configuracao.opcoes_dos_dados o SET orientacao = t.texto
            FROM configuracao.dados_do_candidato d, (VALUES {Orientacoes}) AS t(dado, codigo, texto)
            WHERE o.dado_do_candidato_id = d.id AND d.codigo = t.dado AND o.codigo = t.codigo AND o.orientacao IS NULL;
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql($"""
            UPDATE configuracao.opcoes_dos_dados o SET orientacao = NULL
            FROM configuracao.dados_do_candidato d, (VALUES {Orientacoes}) AS t(dado, codigo, texto)
            WHERE o.dado_do_candidato_id = d.id AND d.codigo = t.dado AND o.codigo = t.codigo AND o.orientacao = t.texto;
            """);
    }

}
