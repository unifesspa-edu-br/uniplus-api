namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DecisaoDaHomologacao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.DecisaoDaHomologacao;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

public sealed class ConferenciaDasCondicoesDoAtoSequenciaTests
{
    private readonly CenarioDaConferenciaDoAto _cenario = new();

    [Fact]
    public async Task ConferirAsync_CicloPublicado_RecusaSemCampo()
    {
        await PrepararComMotivoAsync();
        _cenario.Apuracao.PublicarOCicloSeguinteDe(_cenario.Apuracao.Preliminar);
        CondicoesDoAto resultado = await ConferirComMotivoAsync();
        resultado.Recusas.Select(r => r.Error.Code).Should().Equal(ParecerDaInscricaoErrorCodes.ResultadoJaPublicado);
        resultado.Recusas[0].Field.Should().BeNull();
    }

    [Fact]
    public async Task ConferirAsync_FaseAnteriorPendente_RecusaSemCampo()
    {
        await PrepararComMotivoAsync();
        _cenario.AnteriorPendente();
        CondicoesDoAto resultado = await ConferirComMotivoAsync();
        resultado.Recusas.Select(r => r.Error.Code).Should().Equal(ParecerDaInscricaoErrorCodes.FaseAnteriorNaoConcluida);
        resultado.Recusas[0].Field.Should().BeNull();
    }

    [Fact]
    public async Task ConferirAsync_RecusasIndependentes_RetornaNaOrdemSemValoresDoPedido()
    {
        await _cenario.PrepararAsync();
        _cenario.Apuracao.PublicarOCicloSeguinteDe(_cenario.Apuracao.Preliminar);
        _cenario.AnteriorPendente();
        _cenario.Negar();
        Guid motivo = Guid.NewGuid();
        const string texto = "conteúdo reservado do pedido";
        CondicoesDoAto resultado = await _cenario.ConferirAsync(motivo, texto: texto);
        resultado.Recusas.Select(r => r.Error.Code).Should().Equal(ParecerDaInscricaoErrorCodes.MotivoNaoAceito, ParecerDaInscricaoErrorCodes.ResultadoJaPublicado, ParecerDaInscricaoErrorCodes.FaseAnteriorNaoConcluida, AtoDaBancaErrorCodes.DesignacaoMudou);
        resultado.Recusas.Select(r => r.Field).Should().Equal("motivoId", null, null, null);
        resultado.Recusas.Should().OnlyContain(r => !r.Error.Message.Contains(motivo.ToString(), StringComparison.OrdinalIgnoreCase) && !r.Error.Message.Contains(texto, StringComparison.Ordinal));
    }

    [Fact]
    public async Task ConferirAsync_OcorrenciaInvalidaEOutrasRecusas_PreservaAOrdem()
    {
        await _cenario.PrepararAsync(semResultado: true);
        _cenario.AnteriorPendente();
        _cenario.Negar();
        CondicoesDoAto resultado = await _cenario.ConferirAsync(Guid.NewGuid());
        resultado.Recusas.Select(r => r.Error.Code).Should().Equal(HomologacaoDasInscricoesErrorCodes.ResultadoNaoDeclarado, ParecerDaInscricaoErrorCodes.MotivoNaoAceito, ParecerDaInscricaoErrorCodes.FaseAnteriorNaoConcluida, AtoDaBancaErrorCodes.DesignacaoMudou);
        resultado.Recusas.Select(r => r.Field).Should().Equal(null, "motivoId", null, null);
    }

    [Fact]
    public async Task ConferirAsync_SentidoIncompativelEOutrasRecusas_PreservaAOrdem()
    {
        await _cenario.PrepararAsync();
        MotivoDeDecisaoDoProcesso escolha = _cenario.Escolha(SentidoDoMotivo.Desfavoravel);
        _cenario.Disponibilizar(escolha);
        _cenario.Apuracao.PublicarOCicloSeguinteDe(_cenario.Apuracao.Preliminar);
        _cenario.AnteriorPendente();
        _cenario.Negar();
        CondicoesDoAto resultado = await _cenario.ConferirAsync(escolha.MotivoDeDecisaoOrigemId);
        resultado.Recusas.Select(r => r.Error.Code).Should().Equal(ParecerDaInscricaoErrorCodes.MotivoComSentidoIncompativel, ParecerDaInscricaoErrorCodes.ResultadoJaPublicado, ParecerDaInscricaoErrorCodes.FaseAnteriorNaoConcluida, AtoDaBancaErrorCodes.DesignacaoMudou);
        resultado.Recusas.Select(r => r.Field).Should().Equal("motivoId", null, null, null);
    }

    private Guid _motivo;

    private async Task PrepararComMotivoAsync()
    {
        await _cenario.PrepararAsync();
        MotivoDeDecisaoDoProcesso escolha = _cenario.Escolha(SentidoDoMotivo.Favoravel);
        _cenario.Disponibilizar(escolha);
        _motivo = escolha.MotivoDeDecisaoOrigemId;
    }

    private Task<CondicoesDoAto> ConferirComMotivoAsync() => _cenario.ConferirAsync(_motivo);
}
