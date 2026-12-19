namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.NotasDoEnem;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Application.DTOs.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Application.Queries.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class ObterEnvioAoInepQueryHandlerTests
{
    private readonly CenarioDoEnemDeTeste _cenario = new("2025");
    private readonly IGeracaoDeEnvioAoInepRepository _geracoes = Substitute.For<IGeracaoDeEnvioAoInepRepository>();

    private readonly IRecebimentoDeParteDoEnvioRepository _recebimentos = Substitute.For<IRecebimentoDeParteDoEnvioRepository>();

    [Fact]
    public async Task ListarNotas_ForaDoPeriodo_ConsultaHistorico()
    {
        ILoteDeNotasDoEnemRepository lotes = Substitute.For<ILoteDeNotasDoEnemRepository>();
        Result<IReadOnlyList<LoteDeNotasDoEnemDto>> resultado = await ListarLotesDeNotasQueryHandler.Handle(
            new(_cenario.ProcessoId, _cenario.EtapaDoEnem.Id, "2025", _cenario.VersaoId),
            _cenario.Escopos(CenarioDoEnemDeTeste.DepoisDoEncerramento.AddDays(31)), lotes, CancellationToken.None);
        resultado.IsSuccess.Should().BeTrue();
        await lotes.Received(1).ListarAsync(_cenario.ProcessoId, _cenario.EtapaDoEnem.Id, "2025", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Obter_ForaDoPeriodo_ConsultaEnvio()
    {
        GeracaoDeEnvioAoInep geracao = GeracaoDeEnvioAoInep.Registrar(
            new(_cenario.ProcessoId, _cenario.EtapaDoEnem.Id, "2025"), OrigemDoAtoDeTeste.Nova(),
            "codigo", "v1", new string('a', 64), new("conta", null, DateTimeOffset.UnixEpoch), [Guid.NewGuid()]);
        _geracoes.ObterAsync(_cenario.ProcessoId, _cenario.EtapaDoEnem.Id, "2025", geracao.Id, Arg.Any<CancellationToken>()).Returns(geracao);
        Result<GeracaoDeEnvioDto> resultado = await ObterEnvioAoInepQueryHandler.Handle(
            new(_cenario.ProcessoId, _cenario.EtapaDoEnem.Id, "2025", _cenario.VersaoId, geracao.Id),
            _cenario.Escopos(CenarioDoEnemDeTeste.DepoisDoEncerramento.AddDays(31)), new(_geracoes), _recebimentos, CancellationToken.None);
        resultado.Value!.Id.Should().Be(geracao.Id);
    }

    [Fact]
    public async Task Obter_EnvioDoEscopo_DevolveDtoComPartes()
    {
        GeracaoDeEnvioAoInep geracao = GeracaoDeEnvioAoInep.Registrar(
            new EdicaoDoEnemDaEtapa(_cenario.ProcessoId, _cenario.EtapaSemEnem.Id, "2025"), OrigemDoAtoDeTeste.Nova(),
            "codigo", "v1", new string('a', 64), new AutoriaDoRegistro("conta", null, DateTimeOffset.UnixEpoch), [Guid.NewGuid()]);
        _geracoes.ObterAsync(_cenario.ProcessoId, _cenario.EtapaSemEnem.Id, "2025", geracao.Id, Arg.Any<CancellationToken>())
            .Returns(geracao);
        Result<GeracaoDeEnvioDto> resultado = await ObterAsync(_cenario.EtapaSemEnem.Id, geracao.Id);
        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.Id.Should().Be(geracao.Id);
        resultado.Value.Partes.Should().ContainSingle().Which.Recebimentos.Should().BeEmpty();
        resultado.Value.PartesRecebidas.Should().Be(0);
    }

    [Fact]
    public async Task Obter_EnvioAusenteOuAlheio_Recusa()
    {
        Result<GeracaoDeEnvioDto> resultado = await ObterAsync(_cenario.EtapaDoEnem.Id, Guid.NewGuid());
        resultado.Error!.Code.Should().Be(NotasDoEnemErrorCodes.EnvioAoInepNaoEncontrado);
    }

    [Fact]
    public async Task Obter_EscopoRecusado_PropagaRecusaSemConsultarEnvio()
    {
        Guid etapa = Guid.NewGuid();
        ResolvedorDoEscopoDeNotasDoEnem escopos = Escopos();
        Result<EscopoDeNotasDoEnem> esperado = await escopos.ResolverAsync(_cenario.ProcessoId, etapa, "2025", _cenario.VersaoId, exigeNotaDoEnem: false, CancellationToken.None);
        Result<GeracaoDeEnvioDto> resultado = await ObterAsync(etapa, Guid.NewGuid());
        resultado.Error.Should().Be(esperado.Error);
        await _geracoes.DidNotReceiveWithAnyArgs().ObterAsync(default, default, default!, default, default);
    }

    private ResolvedorDoEscopoDeNotasDoEnem Escopos() => _cenario.Escopos(CenarioDoEnemDeTeste.DepoisDoEncerramento);

    private Task<Result<GeracaoDeEnvioDto>> ObterAsync(Guid etapa, Guid envio) =>
        ObterEnvioAoInepQueryHandler.Handle(new(_cenario.ProcessoId, etapa, "2025", _cenario.VersaoId, envio), Escopos(), new(_geracoes), _recebimentos, CancellationToken.None);
}
