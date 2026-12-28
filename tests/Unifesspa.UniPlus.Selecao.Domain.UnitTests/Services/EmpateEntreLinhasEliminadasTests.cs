namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>As linhas são todas eliminadas pelo corte na Redação, e a indicação pela média não separa ao menos duas: falta saber de qual saem as notas.</summary>
public sealed class EmpateEntreLinhasEliminadasTests
{
    private static readonly Guid Curso = Guid.NewGuid();

    [Theory(DisplayName = "Sem critério de área no edital, decide a primeira área diferente, na ordem oficial, ainda que as seguintes sejam menores")]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void LinhaQueVale_NotasDiferentes_DecideAPrimeiraArea(int area)
    {
        LinhaDoConflito menor = Linha(1, [.. Enumerable.Repeat(Presente(100), 5)]);
        LinhaDoConflito maior = Linha(2, [.. Enumerable.Range(0, 5).Select(posicao => Presente(posicao < area ? 100 : posicao == area ? 101 : 50))]);

        DeveEscolher(2, [], menor, maior);
    }

    [Fact(DisplayName = "A área que o edital usa no desempate vem antes das outras")]
    public void LinhaQueVale_EditalDesempataPorMatematica_VemAntesDaRedacao()
    {
        LinhaDoConflito naRedacao = Linha(1, Presente(200), Presente(100), Presente(100), Presente(100), Presente(100));
        LinhaDoConflito naMatematica = Linha(2, Presente(100), Presente(100), Presente(100), Presente(100), Presente(200));

        DeveEscolher(1, [], naRedacao, naMatematica);
        DeveEscolher(2, [AreaDoEnem.Matematica], naRedacao, naMatematica);
    }

    [Fact(DisplayName = "Com média igual e empate na única área que o edital usa, decide a primeira das demais áreas")]
    public void LinhaQueVale_EditalDesempataSoPelaRedacao_DecideCienciasDaNatureza()
    {
        LinhaDoConflito menorEmNatureza = Linha(1, Presente(380), Presente(500), Presente(500), Presente(500), Presente(500));
        LinhaDoConflito maiorEmNatureza = Linha(2, Presente(380), Presente(520), Presente(480), Presente(500), Presente(500));

        DeveEscolher(2, [AreaDoEnem.Redacao], menorEmNatureza, maiorEmNatureza);
    }

    [Fact(DisplayName = "Com notas iguais, decide a presença na primeira área em que ela difere")]
    public void LinhaQueVale_NotasIguais_DecideAPresenca()
    {
        LinhaDoConflito ausenteEmHumanas = Linha(1, Presente(0), Presente(0), Ausente, Presente(0), Presente(0));
        LinhaDoConflito ausenteEmLinguagensEMatematica = Linha(2, Presente(0), Presente(0), Presente(0), Ausente, Ausente);

        DeveEscolher(2, [], ausenteEmHumanas, ausenteEmLinguagensEMatematica);
    }

    [Fact(DisplayName = "A linha de média menor não entra no desempate, ainda que tenha notas maiores nas áreas")]
    public void LinhaQueVale_MediaMenor_NaoEntraNoDesempate()
    {
        LinhaDoConflito foraDoEmpate = Linha(3, [.. Enumerable.Repeat(Presente(300), 5)]) with { Avaliacoes = [new(Curso, "A", 3, 1)] };
        LinhaDoConflito ausente = Linha(1, Ausente, Presente(0), Presente(0), Presente(0), Presente(0));
        LinhaDoConflito presente = Linha(2, [.. Enumerable.Repeat(Presente(0), 5)]);

        DeveEscolher(2, [], foraDoEmpate, ausente, presente);
    }

    [Theory(DisplayName = "Linhas iguais em notas e presença, inclusive com ausência em todas as áreas, dão o mesmo registro")]
    [InlineData(SituacaoDaProvaNoEnem.Presente)]
    [InlineData(SituacaoDaProvaNoEnem.Ausente)]
    public void LinhaQueVale_LinhasIguais_ApontaUmaDelas(SituacaoDaProvaNoEnem situacao)
    {
        (decimal, SituacaoDaProvaNoEnem)[] areas = [.. Enumerable.Repeat((0m, situacao), 5)];

        LinhaQueValeNoCurso linha = LinhaQueVale([], Linha(1, areas), Linha(2, areas));

        linha.Destino.Should().Be(DestinoDaLinhaNoCurso.NenhumaConcorre);
        linha.NumeroDaLinha.Should().BeOneOf(1, 2);
    }

    private static (decimal, SituacaoDaProvaNoEnem) Ausente => (0, SituacaoDaProvaNoEnem.Ausente);

    private static (decimal, SituacaoDaProvaNoEnem) Presente(decimal nota) => (nota, SituacaoDaProvaNoEnem.Presente);

    private static void DeveEscolher(int numero, string[] areasDoEdital, params LinhaDoConflito[] linhas)
    {
        LinhaQueVale(areasDoEdital, linhas).Should().Be(new LinhaQueValeNoCurso(numero, DestinoDaLinhaNoCurso.NenhumaConcorre));
        LinhaQueVale(areasDoEdital, [.. linhas.Reverse()]).NumeroDaLinha.Should().Be(numero, "a ordem das linhas não decide");
    }

    private static LinhaQueValeNoCurso LinhaQueVale(string[] areasDoEdital, params LinhaDoConflito[] linhas)
    {
        ConfiguracaoPublicada original = VersoesPublicadasDeTeste.Versao([], []);
        CriterioDesempate[] criterios = areasDoEdital.Length == 0 ? [] : [ApoioDoDesempatePorAreaEnem.PorArea(1, areasDoEdital)];
        ConfiguracaoPublicada configuracao = new(original.Cronograma, new AvaliacaoDeclarada([], criterios, CorteNaRedacao()), original.Vagas,
            original.Exigencias, original.Coleta, original.DivulgacaoETaxa, original.IdentificadorLegivel);
        ConflitoDoRetornoDoInep conflito = new(Guid.NewGuid(), Guid.NewGuid(), new(Guid.NewGuid(), null, Guid.NewGuid(), null, null), true, [Curso], linhas, []);
        return LinhasQueConcorremNoCurso.De(configuracao, Guid.NewGuid(), 2024).LinhaQueVale(conflito, Curso);
    }

    private static ConfiguracaoClassificacao CorteNaRedacao()
    {
        ParametrosEliminacaoPorCorteEmAreaDoEnem corte = new(AreaDoEnem.Redacao, 400);
        RegraEliminacao regra = RegraEliminacao.Criar(ReferenciaRegra.De(corte.RegraCorrespondente().Codigo(), "v1", new string('a', 64)), corte).Value!;
        return ConfiguracaoClassificacao.Criar(ApoioDaConfiguracaoClassificacao.DeclaracaoEnemLocal() with { RegrasEliminacao = [regra] }).Value!;
    }

    private static LinhaDoConflito Linha(int numero, params (decimal Nota, SituacaoDaProvaNoEnem Situacao)[] areas) => new(Guid.NewGuid(), numero, "1",
        [.. AreaDoEnem.Todas.Zip(areas, static (codigo, area) => new NotaDoConflito(codigo, area.Nota, area.Situacao))], [new(Curso, "A", 4, 1)]);
}
