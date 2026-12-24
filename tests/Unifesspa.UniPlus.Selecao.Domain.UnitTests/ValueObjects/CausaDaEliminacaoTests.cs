namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ValueObjects;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.NotaDaOferta;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioDoCalculoDaClassificacao;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioDoParecerDaClassificacao;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.ClassificacaoDasInscricoes.PessoasDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.ClassificacaoDasInscricoes.ProcessosDeTeste;

public sealed class CausaDaEliminacaoTests
{
    private static readonly RegraEliminacao CorteEmMatematica = Eliminacao(new ParametrosEliminacaoPorCorteEmAreaDoEnem(AreaDoEnem.Matematica, 480m));

    [Fact(DisplayName = "A falta em dia de prova é mostrada primeiro, mesmo depois dos cortes no edital, e os cortes seguem a ordem do edital")]
    public void NaOrdemDeApresentacao_CorteAntesDaFaltaNoEdital_FaltaPrimeiro()
    {
        RegraEliminacao[] regras = [Corte, CorteEmMatematica, Falta];
        EdicaoComparadaNaNota edicao = Edicao(regras, FaltandoARedacao());

        CausaDaEliminacao.NaOrdemDeApresentacao(CausaDaEliminacao.Da(edicao), Avaliacao(regras)).Should().Equal(PelaRegra(2), PelaRegra(0), PelaRegra(1));
        edicao.Eliminacoes.Select(static eliminacao => eliminacao.PosicaoDaRegra).Should().Equal(0, 1, 2);
    }

    [Fact(DisplayName = "As causas de várias edições ficam juntas, com a edição sem resultado por último e sem repetir a que está em duas")]
    public void NaOrdemDeApresentacao_VariasEdicoes_SemResultadoPorUltimoESemRepeticao()
    {
        RegraEliminacao[] regras = [Corte, CorteEmMatematica, Falta];
        CausaDaEliminacao[] causas = [.. new[] { SemResultado(2025), ComRedacao(380m, 700m, 2024), FaltandoARedacao(2023) }
            .SelectMany(edicao => CausaDaEliminacao.Da(Edicao(regras, edicao)))];

        causas.Should().HaveCount(5);
        CausaDaEliminacao.NaOrdemDeApresentacao(causas, Avaliacao(regras)).Should().Equal(PelaRegra(2), PelaRegra(0), PelaRegra(1), SemResultadoNoInep);
    }

    [Fact(DisplayName = "A mesma regra com outro parâmetro, em outra posição do edital, é outra causa, e as duas seguem a ordem do edital")]
    public void NaOrdemDeApresentacao_MesmaRegraDuasVezes_DuasCausas() =>
        CausaDaEliminacao.NaOrdemDeApresentacao([PelaRegra(1), PelaRegra(0)], Avaliacao(Corte, CorteEmMatematica)).Should().Equal(PelaRegra(0), PelaRegra(1));

    [Fact(DisplayName = "A causa cuja regra não está na avaliação é recusada, mesmo sozinha")]
    public void NaOrdemDeApresentacao_SemARegraNaAvaliacao_Recusa() =>
        FluentActions.Invoking(() => CausaDaEliminacao.NaOrdemDeApresentacao([PelaRegra(1)], Avaliacao(Falta)))
            .Should().Throw<ArgumentException>().WithMessage("*não tem a regra de eliminação 1*");

    [Fact(DisplayName = "Sem causa, não há o que mostrar")]
    public void NaOrdemDeApresentacao_SemCausa_Vazia() => CausaDaEliminacao.NaOrdemDeApresentacao([], Avaliacao(Falta)).Should().BeEmpty();

    [Fact(DisplayName = "A edição sem resultado no INEP tem só essa causa, embora a regra de falta também a atinja")]
    public void Da_SemResultado_VenceAFalta()
    {
        EdicaoComparadaNaNota edicao = Edicao([Falta], SemResultado());

        edicao.Eliminacoes.Should().ContainSingle();
        CausaDaEliminacao.Da(edicao).Should().Equal(SemResultadoNoInep);
    }

    [Fact(DisplayName = "A edição válida não tem causa")]
    public void Da_EdicaoValida_Vazia() => CausaDaEliminacao.Da(Edicao([Corte, Falta], ComNota(700m))).Should().BeEmpty();

    private static EdicaoComparadaNaNota Edicao(RegraEliminacao[] regras, EdicaoDoEnemNaOferta edicao) =>
        CalculoComDuasOpcoes(regras, Pessoa(Helena, edicao).Escolhendo(CursoA)).Participacoes(Helena).Single().Edicoes.Single();

    private static CausaDaEliminacao SemResultadoNoInep => new(SituacaoDaEdicaoComparada.SemResultado, null);

    private static CausaDaEliminacao PelaRegra(int posicao) => new(SituacaoDaEdicaoComparada.Eliminada, posicao);
}
