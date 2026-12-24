namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.VotacaoNasBancas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.Votacao;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Bancas.Votacao;
using Unifesspa.UniPlus.Selecao.Domain.VotacaoNasBancas;

using static AvaliacaoEmVotacaoDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.Enums.SentidoDoMotivo;

using Codigos = Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.Votacao.VotacaoDaBancaErrorCodes;

/// <summary>A votação da banca que decide por unanimidade, do voto ao resultado guardado.</summary>
public sealed class UnanimidadeNaVotacaoTests
{
    private const string Contra = "DESFAVORAVEL";

    // Três titulares: a presidência encerra com dois votos.
    private static AvaliacaoEmVotacaoDeTeste PresidenciaEncerra(ResultadoSemUnanimidade semUnanimidade) =>
        new(RegrasEVotosDeTeste.PorUnanimidade(3, 2, semUnanimidade));

    private static AvaliacaoEmVotacaoDeTeste TodosVotam(ResultadoSemUnanimidade semUnanimidade) =>
        new(RegrasEVotosDeTeste.PorUnanimidade(3, 3, semUnanimidade, EncerramentoDaVotacao.TodosOsTitulares));

    private static ResultadoDaVotacao Resultado(SentidoDoMotivo sentido, FormaDoResultado forma, int favoraveis, int desfavoraveis) =>
        new(new(sentido, favoraveis, desfavoraveis), forma);

    [Fact]
    public void Encerrar_AbaixoDoQuorumComVotosIguais_Recusa()
    {
        AvaliacaoEmVotacaoDeTeste teste = PresidenciaEncerra(ResultadoSemUnanimidade.Desfavoravel);
        teste.Votar(teste.Integrante);

        CodigosDe(teste.Encerrar(teste.Presidencia).Errors).Should().Equal(Codigos.FaltamVotos);
    }

    [Fact]
    public void Encerrar_PelaPresidenciaComLugarSemVoto_DecideComOsVotosRegistrados()
    {
        AvaliacaoEmVotacaoDeTeste teste = PresidenciaEncerra(ResultadoSemUnanimidade.Favoravel);
        teste.Votar(teste.Vice, Informado(Contra));
        teste.Votar(teste.Integrante, Informado(Contra));

        teste.Encerrar(teste.Presidencia).Value!.Resultado
            .Should().Be(Resultado(Desfavoravel, FormaDoResultado.Unanimidade, 0, 2));
    }

    [Theory]
    [InlineData(ResultadoSemUnanimidade.Favoravel, Favoravel)]
    [InlineData(ResultadoSemUnanimidade.Desfavoravel, Desfavoravel)]
    public void Encerrar_EmpateSemOVotoDaPresidencia_ValeOResultadoDoEdital(
        ResultadoSemUnanimidade declarado, SentidoDoMotivo sentido)
    {
        AvaliacaoEmVotacaoDeTeste teste = PresidenciaEncerra(declarado);
        teste.Votar(teste.Vice);
        teste.Votar(teste.Integrante, Informado(Contra));

        teste.Encerrar(teste.Presidencia).Value!.Resultado
            .Should().Be(Resultado(sentido, FormaDoResultado.RegraSemUnanimidade, 1, 1));
    }

    [Theory]
    [InlineData(ResultadoSemUnanimidade.Favoravel, Favoravel)]
    [InlineData(ResultadoSemUnanimidade.Desfavoravel, Desfavoravel)]
    public void Votar_UltimoVotoComDoisContraUm_MostraARegraDoEditalENaoAMaioria(
        ResultadoSemUnanimidade declarado, SentidoDoMotivo sentido)
    {
        AvaliacaoEmVotacaoDeTeste teste = TodosVotam(declarado);
        teste.Votar(teste.Presidencia);
        teste.Votar(teste.Vice);

        teste.Votar(teste.Integrante, Informado(Contra)).Value!.Encerrada!.Resultado
            .Should().Be(Resultado(sentido, FormaDoResultado.RegraSemUnanimidade, 2, 1));
    }

    [Fact]
    public void Votar_VotosDivididosComNovaVotacao_EncerraSemResultadoEAbreAVotacaoSeguinte()
    {
        AvaliacaoEmVotacaoDeTeste teste = TodosVotam(ResultadoSemUnanimidade.NovaVotacao);
        teste.Votar(teste.Presidencia);
        teste.Votar(teste.Vice);

        VotacaoDaAvaliacao encerrada = teste.Votar(teste.Integrante, Informado(Contra)).Value!.Encerrada!;

        (encerrada.Resultado, encerrada.AbreNovaVotacao, teste.Votacoes.NumeroAtual).Should().Be((null, true, 2));
        teste.Decidida().Votacoes.SentidoDaDecisao.Should().Be(Favoravel);
    }

    [Fact]
    public void Encerrar_VotoTrocado_ContaSoOUltimoDoLugar()
    {
        AvaliacaoEmVotacaoDeTeste teste = PresidenciaEncerra(ResultadoSemUnanimidade.Desfavoravel);
        teste.Votar(teste.Vice, Informado(Contra));
        teste.Votar(teste.Integrante);
        teste.Votar(teste.Vice);

        teste.Encerrar(teste.Presidencia).Value!.Resultado
            .Should().Be(Resultado(Favoravel, FormaDoResultado.Unanimidade, 2, 0));
    }
}
