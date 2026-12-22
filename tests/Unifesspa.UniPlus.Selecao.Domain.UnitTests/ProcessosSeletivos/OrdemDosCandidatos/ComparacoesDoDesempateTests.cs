namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OrdemDosCandidatos;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.OrdemDosCandidatos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static CandidatosDeTeste;

public sealed class ComparacoesDoDesempateTests
{
    [Fact(DisplayName = "O critério por área do ENEM compara uma área de cada vez, na ordem declarada")]
    public void De_CriterioPorArea_DevolveUmaComparacaoPorAreaNaOrdem()
    {
        IReadOnlyList<ComparacaoDoDesempate> comparacoes = ComparacoesDoDesempate.De([PorAreas()]);

        comparacoes.Select(static comparacao => comparacao.AreaDoEnem).Should().Equal(AreasDoEdital);
        comparacoes.Select(static comparacao => comparacao.Valor(Pessoa(1).ComAreas(800, 700, 600, 500, 400))).Should().Equal(800, 700, 600, 500, 400);
    }

    [Fact(DisplayName = "As comparações seguem a ordem do desempate, e não a posição do critério na lista")]
    public void De_CriteriosForaDeOrdem_SegueAOrdemDoDesempate() =>
        ComparacoesDoDesempate.De([PorIdade(2), PorAreas(1)]).Select(static comparacao => comparacao.Criterio.Ordem).Should().Equal(1, 1, 1, 1, 1, 2);

    [Fact(DisplayName = "O critério por etapa compara a nota da etapa citada")]
    public void De_CriterioPorEtapa_ComparaANotaDaEtapa()
    {
        Guid etapa = Guid.NewGuid();
        CandidatoNaOferta pessoa = Pessoa(1) with { NotaPorEtapa = new Dictionary<Guid, decimal> { [etapa] = 71.5m, [Guid.NewGuid()] = 90m } };

        Valor(new ParametrosDesempateMaiorNotaEtapa(etapa), pessoa).Should().Be(71.5m);
        Valor(new ParametrosDesempateMaiorNotaEtapa(etapa), Pessoa(2)).Should().BeNull();
    }

    [Fact(DisplayName = "Quem nasceu antes tem o maior valor no critério da idade")]
    public void De_CriterioPorIdade_QuemNasceuAntesTemOMaiorValor()
    {
        ParametrosDesempateMaiorIdade idade = new();

        Valor(idade, Pessoa(1).NascidaEm(2000, 3, 10)).Should().BeGreaterThan(Valor(idade, Pessoa(2).NascidaEm(2000, 3, 11))!.Value);
        Valor(idade, Pessoa(3)).Should().BeNull();
    }

    [Theory(DisplayName = "O critério da pessoa idosa compara a idade calculada com a idade mínima do critério")]
    [InlineData(59, 0)]
    [InlineData(60, 1)]
    [InlineData(61, 1)]
    public void De_CriterioDaPessoaIdosa_ComparaComAIdadeMinima(int idade, int esperado) =>
        Valor(new ParametrosDesempateIdoso(60), Pessoa(1).ComDado("FAIXA_ETARIA", CandidatosDeTeste.Valor(idade))).Should().Be(esperado);

    [Fact(DisplayName = "Sem a idade calculada, a data de nascimento não a substitui no critério da pessoa idosa")]
    public void De_CriterioDaPessoaIdosaSemAIdade_FaltaODado() =>
        Valor(new ParametrosDesempateIdoso(60), Pessoa(1).NascidaEm(1950, 1, 1)).Should().BeNull();

    [Fact(DisplayName = "Na condição sobre dado, o que não foi informado ou não se aplica não atende, e o desconhecido é falta")]
    public void De_CondicaoSobreDado_DistingueNaoAtendidoDeFalta()
    {
        ParametrosCriterioDesempate condicao = PorCondicao("ESCOLA_PUBLICA", Operador.Igual, true).Parametros;

        Valor(condicao, ComEscola(CandidatosDeTeste.Valor(true))).Should().Be(1);
        Valor(condicao, ComEscola(CandidatosDeTeste.Valor(false))).Should().Be(0);
        Valor(condicao, ComEscola(DadoResolvido.NaoInformado())).Should().Be(0);
        Valor(condicao, ComEscola(DadoResolvido.NaoAplicavel())).Should().Be(0);
        Valor(condicao, ComEscola(DadoResolvido.Indeterminado())).Should().BeNull();
        Valor(condicao, Pessoa(1)).Should().BeNull();
    }

    [Fact(DisplayName = "Regra de desempate em versão sem comparação interrompe o cálculo")]
    public void De_VersaoSemComparacao_Lanca()
    {
        CriterioDesempate criterio = Criterio(1, new ParametrosDesempateMaiorIdade(), "v9");

        FluentActions.Invoking(() => ComparacoesDoDesempate.De([criterio])).Should().Throw<InvalidOperationException>().WithMessage("*DESEMPATE_MAIOR_IDADE*v9*");
        ComparacoesDoDesempate.Possui("DESEMPATE_MAIOR_IDADE", "v9").Should().BeFalse();
    }

    private static CandidatoNaOferta ComEscola(DadoResolvido dado) => Pessoa(1).ComDado("ESCOLA_PUBLICA", dado);

    private static decimal? Valor(ParametrosCriterioDesempate parametros, CandidatoNaOferta pessoa) =>
        ComparacoesDoDesempate.De([Criterio(1, parametros)]).Single().Valor(pessoa);
}
