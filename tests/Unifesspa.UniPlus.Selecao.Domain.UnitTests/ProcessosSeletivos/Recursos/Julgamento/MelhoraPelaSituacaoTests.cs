namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Recursos.Julgamento;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;

using static Unifesspa.UniPlus.Selecao.Domain.Enums.SentidoDoMotivo;

using Codigos = Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento.JulgamentoDeRecursoErrorCodes;

/// <summary>Nas matérias que decidem a situação da pessoa, a proposta melhora o resultado sem correção de nota.</summary>
public sealed class MelhoraPelaSituacaoTests
{
    [Theory]
    [InlineData(TipoMotivoDeDecisao.IsencaoDaTaxa, true)]
    [InlineData(TipoMotivoDeDecisao.HomologacaoDasInscricoes, true)]
    [InlineData(TipoMotivoDeDecisao.AnaliseDocumental, true)]
    [InlineData(TipoMotivoDeDecisao.Heteroidentificacao, true)]
    [InlineData(TipoMotivoDeDecisao.AvaliacaoBiopsicossocial, true)]
    [InlineData(TipoMotivoDeDecisao.Classificacao, false)]
    [InlineData(TipoMotivoDeDecisao.GabaritoDaProva, false)]
    [InlineData(TipoMotivoDeDecisao.NotaDaEtapa, false)]
    public void Basta_EmCadaTipoDeDecisao(TipoMotivoDeDecisao tipo, bool basta) => MelhoraPelaSituacao.Basta(tipo).Should().Be(basta);

    [Fact]
    public void Basta_TipoDesconhecido_Lanca() =>
        FluentActions.Invoking(() => MelhoraPelaSituacao.Basta((TipoMotivoDeDecisao)99)).Should().Throw<ArgumentOutOfRangeException>();

    [Theory(DisplayName = "Com correção que melhora, a proposta melhora também na matéria que depende de nota")]
    [InlineData(TipoMotivoDeDecisao.Classificacao, false, false)]
    [InlineData(TipoMotivoDeDecisao.Classificacao, true, true)]
    [InlineData(TipoMotivoDeDecisao.AnaliseDocumental, false, true)]
    public void Propor_JuntaAMateriaEACorrecao(TipoMotivoDeDecisao materia, bool correcaoMelhora, bool melhora) =>
        new JulgamentoDeTeste(tipo: materia).Propor(correcaoMelhora).ItemMelhora.Should().Be(melhora);

    [Theory(DisplayName = "Na matéria das bancas da habilitação, a proposta aprovada não se devolve e se defere sem correção")]
    [InlineData(TipoMotivoDeDecisao.AnaliseDocumental)]
    [InlineData(TipoMotivoDeDecisao.Heteroidentificacao)]
    [InlineData(TipoMotivoDeDecisao.AvaliacaoBiopsicossocial)]
    public void MateriaDeSituacao_Favoravel_DefereSemDevolucao(TipoMotivoDeDecisao materia)
    {
        JulgamentoDeTeste teste = new(tipo: materia);
        teste.Propor(itemMelhora: false);
        teste.EncerrarVotacao(Favoravel);
        MotivoDeDecisaoDoProcesso motivo = teste.Motivo(Favoravel);

        teste.Devolver().Errors.Select(static erro => erro.Error.Code).Should().Equal(Codigos.VotacaoEncerrada);
        teste.Decidir(teste.Pedido(motivo), [motivo]).Value!.Sentido.Should().Be(Favoravel);
    }

    [Theory(DisplayName = "Na matéria das bancas da habilitação, a proposta rejeitada também conclui o julgamento")]
    [InlineData(TipoMotivoDeDecisao.AnaliseDocumental)]
    [InlineData(TipoMotivoDeDecisao.Heteroidentificacao)]
    [InlineData(TipoMotivoDeDecisao.AvaliacaoBiopsicossocial)]
    public void MateriaDeSituacao_Desfavoravel_Conclui(TipoMotivoDeDecisao materia)
    {
        JulgamentoDeTeste teste = new(tipo: materia);
        teste.Propor(itemMelhora: false);
        teste.EncerrarVotacao(Desfavoravel);
        MotivoDeDecisaoDoProcesso motivo = teste.Motivo(Desfavoravel);

        teste.Decidir(teste.Pedido(motivo), [motivo]).Value!.Sentido.Should().Be(Desfavoravel);
    }
}
