namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DecisaoDaHomologacao;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Services.DecisaoDaHomologacao;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

public sealed class ConferenciaDasCondicoesDoAtoMotivoTests
{
    private readonly CenarioDaConferenciaDoAto _cenario = new();

    [Fact]
    public async Task ConferirAsync_MotivoVazio_RecusaSemConsultarEscolhas()
    {
        await _cenario.PrepararAsync();
        CondicoesDoAto resultado = await _cenario.ConferirAsync(Guid.Empty);
        Codigos(resultado).Should().Equal(ParecerDaInscricaoErrorCodes.MotivoNaoInformado);
        resultado.Recusas[0].Field.Should().Be("motivoId");
        await _cenario.Motivos.DidNotReceiveWithAnyArgs().ListarDaVersaoPublicadaAsync(default, default, default);
    }

    [Fact]
    public async Task ConferirAsync_MotivoForaDasEscolhasDaVersao_Recusa()
    {
        await _cenario.PrepararAsync();
        MotivoDeDecisaoDoProcesso escolha = _cenario.Escolha(SentidoDoMotivo.Favoravel);
        _cenario.Disponibilizar();
        CondicoesDoAto resultado = await _cenario.ConferirAsync(escolha.MotivoDeDecisaoOrigemId);
        Codigos(resultado).Should().Equal(ParecerDaInscricaoErrorCodes.MotivoNaoAceito);
        await _cenario.Motivos.Received(1).ListarDaVersaoPublicadaAsync(_cenario.Apuracao.ProcessoId, _cenario.Apuracao.NumeroDaVersao, Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task ConferirAsync_MotivoDeOutraFaseOuTipo_Recusa(bool outraFase, bool outroTipo)
    {
        await _cenario.PrepararAsync();
        MotivoDeDecisaoDoProcesso escolha = _cenario.Escolha(SentidoDoMotivo.Favoravel, outraFase, outroTipo);
        _cenario.Disponibilizar(escolha);
        CondicoesDoAto resultado = await _cenario.ConferirAsync(escolha.MotivoDeDecisaoOrigemId);
        Codigos(resultado).Should().Equal(ParecerDaInscricaoErrorCodes.MotivoNaoAceito);
        resultado.Recusas[0].Field.Should().Be("motivoId");
    }

    [Theory]
    [InlineData("DEFERIDA", SentidoDoMotivo.Desfavoravel)]
    [InlineData("INDEFERIDA", SentidoDoMotivo.Favoravel)]
    public async Task ConferirAsync_SentidoIncompativel_Recusa(string decisao, SentidoDoMotivo sentido)
    {
        await _cenario.PrepararAsync();
        MotivoDeDecisaoDoProcesso escolha = _cenario.Escolha(sentido);
        _cenario.Disponibilizar(escolha);
        CondicoesDoAto resultado = await _cenario.ConferirAsync(escolha.MotivoDeDecisaoOrigemId, decisao);
        Codigos(resultado).Should().Equal(ParecerDaInscricaoErrorCodes.MotivoComSentidoIncompativel);
        resultado.Recusas[0].Field.Should().Be("motivoId");
    }

    [Fact]
    public async Task ConferirAsync_ResultadoInvalido_NaoRecusaSentido()
    {
        await _cenario.PrepararAsync();
        MotivoDeDecisaoDoProcesso escolha = _cenario.Escolha(SentidoDoMotivo.Desfavoravel);
        _cenario.Disponibilizar(escolha);
        CondicoesDoAto resultado = await _cenario.ConferirAsync(escolha.MotivoDeDecisaoOrigemId, null);
        resultado.Recusas.Should().BeEmpty();
    }

    private static IEnumerable<string> Codigos(CondicoesDoAto resultado) => resultado.Recusas.Select(r => r.Error.Code);
}
