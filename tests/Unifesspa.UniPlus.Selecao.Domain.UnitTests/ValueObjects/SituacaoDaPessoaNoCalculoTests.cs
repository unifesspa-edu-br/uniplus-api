namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ValueObjects;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioDoCalculoDaClassificacao;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioDoParecerDaClassificacao;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.ClassificacaoDasInscricoes.PessoasDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.ClassificacaoDasInscricoes.ProcessosDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OrdemDosCandidatos.CandidatosDeTeste;

public sealed class SituacaoDaPessoaNoCalculoTests
{
    private static readonly RegraEliminacao CorteEmMatematica = Eliminacao(new ParametrosEliminacaoPorCorteEmAreaDoEnem(AreaDoEnem.Matematica, 400m));

    [Fact(DisplayName = "Quem foi eliminado só na 2ª opção tem o sentido favorável, e a causa da 2ª opção continua informada")]
    public void De_EliminadaSoNaSegundaOpcao_Favoravel()
    {
        CalculoDaClassificacao calculo = CalculoComDuasOpcoes([Corte],
            Pessoa(Helena, ComNota(700m)).Escolhendo((CursoA, [ComNota(700m)]), (CursoB, [ComRedacao(380m, 900m)])));

        SituacaoDaPessoaNoCalculo situacao = calculo.Situacao(Helena);

        calculo.Participacoes(Helena).Select(static p => (p.NumeroDaOpcao, p.Situacao)).Should().Equal(
            (1, SituacaoDaParticipacao.Classificavel), (2, SituacaoDaParticipacao.Eliminada));
        (situacao.CalculoId, situacao.InscricaoId, situacao.Sentido).Should().Be((calculo.Id, Identidade(Helena), SentidoDoMotivo.Favoravel));
        situacao.Causas.Should().BeEquivalentTo([PelaRegra(0)]);
    }

    [Fact(DisplayName = "Quem foi eliminado em todas as opções tem o sentido desfavorável, com as causas de todas elas, sem repetição")]
    public void De_EliminadaEmTodasAsOpcoes_Desfavoravel()
    {
        SituacaoDaPessoaNoCalculo situacao = CalculoComDuasOpcoes([Corte, Falta],
            Pessoa(Helena, ComRedacao(380m, 900m)).Escolhendo((CursoA, [ComRedacao(380m, 900m)]), (CursoB, [FaltandoARedacao()]))).Situacao(Helena);

        situacao.Sentido.Should().Be(SentidoDoMotivo.Desfavoravel);
        situacao.Causas.Should().BeEquivalentTo([PelaRegra(0), PelaRegra(1)]);
    }

    [Fact(DisplayName = "Quem só tem edições válidas tem o sentido favorável, sem nenhuma causa")]
    public void De_SemEliminacao_FavoravelSemCausa()
    {
        SituacaoDaPessoaNoCalculo situacao = CalculoComDuasOpcoes([Corte], Pessoa(Helena, ComNota(700m)).Escolhendo(CursoA)).Situacao(Helena);

        situacao.Sentido.Should().Be(SentidoDoMotivo.Favoravel);
        situacao.Causas.Should().BeEmpty();
    }

    [Fact(DisplayName = "Não ter resultado no INEP e faltar são causas diferentes, embora a regra de falta atinja as duas")]
    public void De_SemResultadoEFalta_CausasDiferentes()
    {
        CalculoDaClassificacao calculo = CalculoComDuasOpcoes([Falta],
            Pessoa(Helena, SemResultado()).Escolhendo(CursoA), Pessoa(Marlene, FaltandoARedacao()).Escolhendo(CursoA));

        calculo.Participacoes(Helena).Single().Edicoes.Single().Eliminacoes.Should().ContainSingle();
        calculo.Situacao(Helena).Causas.Should().BeEquivalentTo([SemResultadoNoInep]);
        calculo.Situacao(Marlene).Causas.Should().BeEquivalentTo([PelaRegra(0)]);
    }

    [Fact(DisplayName = "Uma edição sem resultado e outra eliminada dão as duas causas")]
    public void De_EdicoesComSituacoesDiferentes_JuntaAsCausas() =>
        Registrar(Concluida()).Situacao(SemEdicaoValida).Causas.Should().BeEquivalentTo([PelaRegra(0), PelaRegra(1), SemResultadoNoInep]);

    [Fact(DisplayName = "A mesma regra com parâmetros diferentes dá causas diferentes, porque a causa é a posição da regra")]
    public void De_MesmaRegraComOutroParametro_CausasDiferentes()
    {
        CalculoDaClassificacao calculo = CalculoComDuasOpcoes([Corte, CorteEmMatematica],
            Pessoa(Helena, ComRedacao(380m, 900m)).Escolhendo(CursoA),
            Pessoa(Marlene, ComNotas(PesosIguais, [700m, 700m, 380m, 700m, 700m])).Escolhendo(CursoA));

        calculo.Situacao(Helena).Causas.Should().BeEquivalentTo([PelaRegra(0)]);
        calculo.Situacao(Marlene).Causas.Should().BeEquivalentTo([PelaRegra(1)]);
    }

    [Fact(DisplayName = "Sem participação não há situação")]
    public void De_SemParticipacao_LancaExcecao() =>
        FluentActions.Invoking(() => SituacaoDaPessoaNoCalculo.De([])).Should().Throw<ArgumentException>();

    [Fact(DisplayName = "Participações de inscrições ou de cálculos diferentes não formam a situação de uma pessoa")]
    public void De_ParticipacoesMisturadas_LancaExcecao()
    {
        ParticipacaoNoCalculo[] deUm = [.. Registrar(Concluida()).Ofertas.Single().Participacoes];
        ParticipacaoNoCalculo[] deOutro = [.. Registrar(Concluida()).Ofertas.Single().Participacoes];

        FluentActions.Invoking(() => SituacaoDaPessoaNoCalculo.De(deUm)).Should().Throw<ArgumentException>();
        FluentActions.Invoking(() => SituacaoDaPessoaNoCalculo.De([deUm[0], deOutro[0]])).Should().Throw<ArgumentException>();
    }

    private static CausaDaEliminacao SemResultadoNoInep => new(SituacaoDaEdicaoComparada.SemResultado, null);

    private static CausaDaEliminacao PelaRegra(int posicao) => new(SituacaoDaEdicaoComparada.Eliminada, posicao);
}
