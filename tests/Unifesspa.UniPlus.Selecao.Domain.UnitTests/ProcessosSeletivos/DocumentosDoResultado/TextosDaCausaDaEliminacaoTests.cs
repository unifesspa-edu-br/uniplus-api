namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.DocumentosDoResultado;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.ClassificacaoDasInscricoes.ProcessosDeTeste;

public sealed class TextosDaCausaDaEliminacaoTests
{
    public static TheoryData<ParametrosRegraEliminacao, string> Regras => new()
    {
        { new ParametrosEliminacaoPorCorteEmAreaDoEnem(AreaDoEnem.Redacao, 400.0000m), "Nota abaixo de 400 em Redação" },
        { new ParametrosEliminacaoPorCorteEmAreaDoEnem(AreaDoEnem.Matematica, 450.50m), "Nota abaixo de 450,5 em Matemática e suas Tecnologias" },
        { new ParametrosEliminacaoPorZeroEmAreaDoEnem(), "Nota zero em área do ENEM" },
        { new ParametrosEliminacaoPorFaltaEmDiaDeProvaDoEnem(), "Falta em dia de prova do ENEM" },
        { new ParametrosEliminacaoPorNotaMinimaNaEtapa(EtapaDoEnem.Id, 1000m), "Nota abaixo de 1000 em Etapa de teste" },
        { new ParametrosEliminacaoPorAusenciaNaEtapa(EtapaDoEnem.Id), "Ausência em Etapa de teste" },
    };

    [Theory(DisplayName = "Cada regra tem um texto com o número do edital, a área e a etapa pelo nome")]
    [MemberData(nameof(Regras))]
    public void De_Regra_Texto(ParametrosRegraEliminacao parametros, string texto) =>
        TextosDaCausaDaEliminacao.De(PelaRegra(0), ComRegra(parametros)).Should().Be(texto);

    [Fact(DisplayName = "A edição sem resultado tem o texto dela, que não fala em falta")]
    public void De_SemResultado_Texto() =>
        TextosDaCausaDaEliminacao.De(new(SituacaoDaEdicaoComparada.SemResultado, null), Avaliacao(Falta)).Should().Be("Sem resultado no INEP");

    [Fact(DisplayName = "A posição escolhe a regra quando a avaliação tem duas do mesmo tipo")]
    public void De_DuasRegrasIguais_UsaAPosicao() =>
        TextosDaCausaDaEliminacao.De(PelaRegra(1), Avaliacao(Corte, Eliminacao(new ParametrosEliminacaoPorCorteEmAreaDoEnem(AreaDoEnem.Matematica, 300m))))
            .Should().Be("Nota abaixo de 300 em Matemática e suas Tecnologias");

    [Fact(DisplayName = "A causa cuja regra ou etapa não está na avaliação é recusada")]
    public void De_SemODadoNaAvaliacao_Recusa()
    {
        Recusa(PelaRegra(1), Avaliacao(Corte), "*não tem a regra de eliminação 1*");
        Recusa(PelaRegra(0), ComRegra(new ParametrosEliminacaoPorAusenciaNaEtapa(Guid.CreateVersion7())), "*etapa*não está na avaliação*");
    }

    [Fact(DisplayName = "O nome da área vem do quadro de pesos do edital, e a área fora dele é recusada pelo código")]
    public void NomeDaAreaDoEnem_DoQuadroDoEdital()
    {
        AvaliacaoDeclarada avaliacao = Avaliacao(Corte);

        avaliacao.NomeDaAreaDoEnem(AreaDoEnem.Matematica).Should().Be("Matemática e suas Tecnologias");
        foreach (AvaliacaoDeclarada semAArea in new[] { avaliacao, new AvaliacaoDeclarada([], [], null) })
            FluentActions.Invoking(() => semAArea.NomeDaAreaDoEnem("AREA_FICTICIA")).Should().Throw<ArgumentException>()
                .WithMessage("*AREA_FICTICIA não está no quadro de pesos por área*");
    }

    [Fact(DisplayName = "A edição válida não é causa de eliminação")]
    public void De_EdicaoValida_Recusa() => Recusa(new(SituacaoDaEdicaoComparada.Valida, null), Avaliacao(Corte), "*não é de eliminação*");

    private static CausaDaEliminacao PelaRegra(int posicao) => new(SituacaoDaEdicaoComparada.Eliminada, posicao);

    private static AvaliacaoDeclarada ComRegra(ParametrosRegraEliminacao parametros) => Avaliacao(Eliminacao(parametros));

    private static void Recusa(CausaDaEliminacao causa, AvaliacaoDeclarada avaliacao, string mensagem) =>
        FluentActions.Invoking(() => TextosDaCausaDaEliminacao.De(causa, avaliacao)).Should().Throw<ArgumentException>().WithMessage(mensagem);
}
