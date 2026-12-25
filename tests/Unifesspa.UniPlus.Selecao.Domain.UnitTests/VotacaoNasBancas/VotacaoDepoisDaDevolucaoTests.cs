namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.VotacaoNasBancas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.Votacao;
using Unifesspa.UniPlus.Selecao.Domain.VotacaoNasBancas;

public sealed class VotacaoDepoisDaDevolucaoTests
{
    private readonly AvaliacaoEmVotacaoDeTeste _teste = new();

    [Fact]
    public void ParecerDevolvido_AbreASeguinteSemVotoNemSentido()
    {
        VotacoesDaAvaliacao votacoes = _teste.Decidida().Devolvida().Votacoes;

        (votacoes.NumeroAtual, votacoes.SentidoDaDecisao, votacoes.VotosRegistrados, votacoes.SituacaoCom(false))
            .Should().Be((2, null, 0, SituacaoDaVotacao.Aberta));
        votacoes.VotoDe(_teste.Presidencia.Pessoa).Should().BeNull();
        votacoes.Encerradas.Should().ContainSingle();
    }

    [Fact]
    public void ParecerDevolvido_ANovaVotacaoDecideComOsVotosNovos()
    {
        _teste.Decidida().Devolvida().Decidida("DESFAVORAVEL");

        VotacoesDaAvaliacao votacoes = _teste.Votacoes;
        (votacoes.NumeroAtual, votacoes.SentidoDaDecisao, votacoes.Encerradas.Count)
            .Should().Be((2, SentidoDoMotivo.Desfavoravel, 2));
    }

    [Fact]
    public void ParecerDevolvidoDuasVezes_AbreATerceira() =>
        _teste.Decidida().Devolvida().Decidida().Devolvida().Votacoes.NumeroAtual.Should().Be(3);

    [Fact]
    public void Votar_NaVotacaoDevolvida_RecusaONumero()
    {
        _teste.Decidida().Devolvida();

        Result<VotoRegistrado> voto = _teste.Votar(_teste.Presidencia, numero: 1);

        AvaliacaoEmVotacaoDeTeste.CodigosDe(voto.Errors).Should().Equal(VotacaoDaBancaErrorCodes.NumeroEncerrado);
    }

    [Fact]
    public void AnteriorSemDecisao_DevolvidaTinhaDecidido_NaoEAnunciada() =>
        _teste.Decidida().Devolvida().Votacoes.AnteriorSemDecisao.Should().BeNull();

    [Fact]
    public void AnteriorSemDecisao_EmpateQueMandaVotarDeNovo_InformaONumero()
    {
        AvaliacaoEmVotacaoDeTeste teste = new(AvaliacaoEmVotacaoDeTeste.QuatroVotamComNovaVotacao);
        teste.Votar(teste.Presidencia);
        teste.Votar(teste.Vice);
        teste.Votar(teste.Integrante, AvaliacaoEmVotacaoDeTeste.Informado("DESFAVORAVEL"));
        teste.Votar(teste.OutrosIntegrantes[0], AvaliacaoEmVotacaoDeTeste.Informado("DESFAVORAVEL"));

        teste.Votacoes.AnteriorSemDecisao.Should().Be(1);
    }

    [Fact]
    public void VotoDaSeguinte_SemADevolucaoLida_ValeAVotacaoNova()
    {
        _teste.Decidida().Devolvida().Votar(_teste.Presidencia);

        VotacoesDaAvaliacao votacoes = _teste.LidasSemADevolucao;

        (votacoes.NumeroAtual, votacoes.VotosRegistrados, votacoes.SentidoDaDecisao, votacoes.SituacaoCom(true))
            .Should().Be((2, 1, null, SituacaoDaVotacao.Aberta));
        (votacoes.Decisiva, votacoes.AnteriorSemDecisao, votacoes.PlacarEObservacoesDaDecisao()).Should().Be((null, null, null));
        votacoes.VotoDe(_teste.Presidencia.Pessoa).Should().NotBeNull();
    }

    [Fact]
    public void VotoDaSeguinte_SemOEncerramentoDaAnteriorLido_ValeAVotacaoNova()
    {
        _teste.Decidida().Devolvida().Votar(_teste.Presidencia);

        VotacoesDaAvaliacao votacoes = _teste.LidasSemOEncerramento;

        (votacoes.NumeroAtual, votacoes.VotosRegistrados, votacoes.SentidoDaDecisao).Should().Be((2, 1, null));
    }

    [Fact]
    public void Construir_DevolucaoDeVotacaoDesconhecida_Falha() =>
        FluentActions.Invoking(() => new VotacoesDaAvaliacao(_teste.Id, [], [], [Guid.CreateVersion7()]))
            .Should().Throw<ArgumentException>();
}
