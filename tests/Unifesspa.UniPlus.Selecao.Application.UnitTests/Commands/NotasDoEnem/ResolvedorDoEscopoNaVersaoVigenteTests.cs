namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.NotasDoEnem;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>
/// O escopo do envio e do retorno do INEP vem da versão vigente no instante, a mesma em que a autorização decide, e não da
/// versão de maior número: uma retificação publicada que ainda não vigora não rege o ato.
/// </summary>
public sealed class ResolvedorDoEscopoNaVersaoVigenteTests
{
    private const string Edicao = "2025";

    private static readonly DateTimeOffset RetificacaoVigoraEm = CenarioDoEnemDeTeste.DepoisDoEncerramento.AddDays(10);
    private static readonly DateTimeOffset FimDoPeriodoRetificado = RetificacaoVigoraEm.AddDays(-5);

    private readonly CenarioDoEnemDeTeste _cenario = new(Edicao);

    private Task<Result<EscopoDeNotasDoEnem>> Resolver(DateTimeOffset instante, Guid? versaoAutorizadaId = null) =>
        _cenario.Escopos(instante).ResolverAsync(
            _cenario.ProcessoId, _cenario.EtapaDoEnem.Id, Edicao, versaoAutorizadaId ?? _cenario.VersaoId, exigeNotaDoEnem: true,
            CancellationToken.None);

    [Fact(DisplayName = "a retificação publicada que ainda não vigora não rege o escopo: vale a versão vigente, mesmo de menor número")]
    public async Task RetificacaoPorVigorar_ValeAVigente()
    {
        _cenario.PublicarRetificacao(RetificacaoVigoraEm, FimDoPeriodoRetificado);

        Result<EscopoDeNotasDoEnem> resultado = await Resolver(RetificacaoVigoraEm.AddTicks(-1));

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        resultado.Value!.VersaoConfiguracaoId.Should().Be(_cenario.VersaoId);
        resultado.Value.Inscricao!.Fim.Should().Be(DivulgacaoDeTeste.FimDoPeriodo);
    }

    [Fact(DisplayName = "no instante em que a retificação passa a vigorar, o escopo é o dela")]
    public async Task RetificacaoVigorando_ValeARetificada()
    {
        VersaoConfiguracao retificada = _cenario.PublicarRetificacao(RetificacaoVigoraEm, FimDoPeriodoRetificado);

        Result<EscopoDeNotasDoEnem> resultado = await Resolver(RetificacaoVigoraEm, retificada.Id);

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        resultado.Value!.VersaoConfiguracaoId.Should().Be(retificada.Id);
        resultado.Value.Inscricao!.Fim.Should().Be(FimDoPeriodoRetificado);
    }

    [Fact(DisplayName = "a retificação que vigora depois da autorização recusa o escopo com a configuração mudou, sem ler mais nada")]
    public async Task RetificacaoDepoisDaAutorizacao_RecusaComConfiguracaoMudou()
    {
        _cenario.PublicarRetificacao(RetificacaoVigoraEm, FimDoPeriodoRetificado);

        Result<EscopoDeNotasDoEnem> naAutorizacao = await Resolver(RetificacaoVigoraEm.AddMinutes(-1));
        Result<EscopoDeNotasDoEnem> sobOBloqueio = await Resolver(RetificacaoVigoraEm.AddMinutes(1));

        naAutorizacao.IsSuccess.Should().BeTrue(naAutorizacao.Error?.Message);
        sobOBloqueio.Error!.Code.Should().Be(AtoDaBancaErrorCodes.ConfiguracaoMudou);
    }

    [Fact(DisplayName = "a autorização dada à versão retificada, que ainda não vigora, também é recusada com a configuração mudou")]
    public async Task AutorizacaoDeVersaoQueNaoVigora_RecusaComConfiguracaoMudou()
    {
        VersaoConfiguracao retificada = _cenario.PublicarRetificacao(RetificacaoVigoraEm, FimDoPeriodoRetificado);

        Result<EscopoDeNotasDoEnem> resultado = await Resolver(RetificacaoVigoraEm.AddTicks(-1), retificada.Id);

        resultado.Error!.Code.Should().Be(AtoDaBancaErrorCodes.ConfiguracaoMudou);
    }

    [Fact(DisplayName = "o processo sem versão vigente no instante é recusado como publicação vigente ausente")]
    public async Task SemVersaoVigente_ProcessoExistente_VigenteAusente()
    {
        _cenario.Processos.ObterVersaoVigenteAsync(_cenario.ProcessoId, Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>()).Returns((VersaoConfiguracao?)null);
        _cenario.Processos.ExisteAsync(_cenario.ProcessoId, Arg.Any<CancellationToken>()).Returns(true);

        Result<EscopoDeNotasDoEnem> resultado = await Resolver(CenarioDoEnemDeTeste.DepoisDoEncerramento);

        resultado.Error!.Code.Should().Be("Snapshot.VigenteAusente");
    }

    [Fact(DisplayName = "o processo que não existe é recusado como não encontrado")]
    public async Task SemVersaoVigente_ProcessoInexistente_NaoEncontrado()
    {
        _cenario.Processos.ObterVersaoVigenteAsync(_cenario.ProcessoId, Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>()).Returns((VersaoConfiguracao?)null);
        _cenario.Processos.ExisteAsync(_cenario.ProcessoId, Arg.Any<CancellationToken>()).Returns(false);

        Result<EscopoDeNotasDoEnem> resultado = await Resolver(CenarioDoEnemDeTeste.DepoisDoEncerramento);

        resultado.Error!.Code.Should().Be("ProcessoSeletivo.NaoEncontrado");
    }
}
