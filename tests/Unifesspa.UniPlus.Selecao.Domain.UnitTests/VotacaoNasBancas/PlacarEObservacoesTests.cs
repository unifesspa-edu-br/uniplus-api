namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.VotacaoNasBancas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.Votacao;

using static AvaliacaoEmVotacaoDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.Enums.SentidoDoMotivo;

/// <summary>O que se mostra de uma votação depois que ela decide: o placar e as observações por sentido.</summary>
public sealed class PlacarEObservacoesTests
{
    private const string Contra = "DESFAVORAVEL";

    private static void Votar(AvaliacaoEmVotacaoDeTeste teste, DesignacaoNaBanca quem, string observacao, string sentido = "FAVORAVEL") =>
        teste.Votar(quem, Informado(sentido, observacao)).IsSuccess.Should().BeTrue();

    [Fact]
    public void PlacarEObservacoes_VotacaoAberta_NaoHaOQueMostrar()
    {
        AvaliacaoEmVotacaoDeTeste teste = new();
        teste.Votar(teste.Presidencia);

        teste.Votacoes.PlacarEObservacoesDaDecisao().Should().BeNull();
    }

    [Fact]
    public void PlacarEObservacoes_VotacaoSemMaioria_NaoHaOQueMostrar()
    {
        AvaliacaoEmVotacaoDeTeste teste = new(QuatroVotamComNovaVotacao);
        teste.Votar(teste.Presidencia);
        teste.Votar(teste.Vice);
        teste.Votar(teste.Integrante, Informado(Contra));
        teste.Votar(teste.OutrosIntegrantes[0], Informado(Contra));

        teste.Votacoes.PlacarEObservacoesDaDecisao().Should().BeNull();
    }

    [Fact]
    public void PlacarEObservacoes_VotacaoDecidida_SeparaPorSentidoNaQuantidadeDoPlacar()
    {
        AvaliacaoEmVotacaoDeTeste teste = new();
        Votar(teste, teste.Presidencia, "atende ao edital");
        Votar(teste, teste.Vice, "falta a assinatura", Contra);
        Votar(teste, teste.Integrante, "documento completo");

        PlacarEObservacoes decisao = teste.Votacoes.PlacarEObservacoesDaDecisao()!;

        (decisao.Placar.Sentido, decisao.Placar.Favoraveis, decisao.Placar.Desfavoraveis).Should().Be((Favoravel, 2, 1));
        decisao.Favoraveis.Should().Equal("atende ao edital", "documento completo");
        decisao.Desfavoraveis.Should().Equal("falta a assinatura");
    }

    // Comparação ordinal: a maiúscula vem antes de qualquer minúscula.
    [Fact]
    public void PlacarEObservacoes_Observacoes_SaemEmOrdemDoTextoENaoDoRegistro()
    {
        AvaliacaoEmVotacaoDeTeste teste = new();
        Votar(teste, teste.Presidencia, "conferido");
        Votar(teste, teste.Vice, "aceito");
        Votar(teste, teste.Integrante, "Visto");

        teste.Votacoes.PlacarEObservacoesDaDecisao()!.Favoraveis.Should().Equal("Visto", "aceito", "conferido");
    }

    [Fact]
    public void PlacarEObservacoes_VotoMudado_MostraSoOQueConta()
    {
        AvaliacaoEmVotacaoDeTeste teste = new();
        Votar(teste, teste.Presidencia, "primeira leitura", Contra);
        Votar(teste, teste.Presidencia, "segunda leitura");
        Votar(teste, teste.Vice, "segunda leitura");
        Votar(teste, teste.Integrante, "segunda leitura");

        PlacarEObservacoes decisao = teste.Votacoes.PlacarEObservacoesDaDecisao()!;

        decisao.Favoraveis.Should().Equal("segunda leitura", "segunda leitura", "segunda leitura");
        decisao.Desfavoraveis.Should().BeEmpty();
    }

    [Fact]
    public void PlacarEObservacoes_DecididaNaSegundaVotacao_MostraSoOsVotosDela()
    {
        AvaliacaoEmVotacaoDeTeste teste = new(QuatroVotamComNovaVotacao);
        Votar(teste, teste.Presidencia, "da primeira");
        Votar(teste, teste.Vice, "da primeira");
        Votar(teste, teste.Integrante, "da primeira", Contra);
        Votar(teste, teste.OutrosIntegrantes[0], "da primeira", Contra);
        Votar(teste, teste.Presidencia, "da segunda", Contra);
        Votar(teste, teste.Vice, "da segunda", Contra);
        Votar(teste, teste.Integrante, "da segunda", Contra);
        Votar(teste, teste.OutrosIntegrantes[0], "da segunda");

        PlacarEObservacoes decisao = teste.Votacoes.PlacarEObservacoesDaDecisao()!;

        decisao.Favoraveis.Should().Equal("da segunda");
        decisao.Desfavoraveis.Should().Equal("da segunda", "da segunda", "da segunda");
    }

    [Fact]
    public void ToString_NaoMostraAsObservacoes() =>
        new AvaliacaoEmVotacaoDeTeste().Decidida().Votacoes.PlacarEObservacoesDaDecisao()!.ToString()
            .Should().Be(nameof(PlacarEObservacoes));
}
