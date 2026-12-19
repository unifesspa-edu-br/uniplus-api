namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.NotasDoEnem;

using AwesomeAssertions;

using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Application.DTOs.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Application.Services.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class GerarEnvioAoInepRecusasAcumuladasTests
{
    private readonly CenarioDoEnemDeTeste _cenario = new("2025");
    private readonly IInscritosDaEdicaoDoEnem _inscritos = Substitute.For<IInscritosDaEdicaoDoEnem>();
    private readonly IGeracaoDeEnvioAoInepRepository _geracoes = Substitute.For<IGeracaoDeEnvioAoInepRepository>();

    [Theory]
    [InlineData("edicao", false, NotasDoEnemErrorCodes.EdicaoNaoAdmitida, NotasDoEnemErrorCodes.LeiauteIndisponivel)]
    [InlineData("etapa", false, NotasDoEnemErrorCodes.EtapaNaoEncontrada, NotasDoEnemErrorCodes.LeiauteIndisponivel)]
    [InlineData("valido", true, NotasDoEnemErrorCodes.LeiauteIndisponivel, NotasDoEnemErrorCodes.InscricoesEmAndamento)]
    [InlineData("valido", false, NotasDoEnemErrorCodes.LeiauteIndisponivel, null)]
    public async Task Gerar_LeiauteInvalido_AcumulaRecusasNaOrdem(string escopo, bool aberto, string primeira, string? segunda)
    {
        Result<GeracaoDeEnvioDto> resultado = await GerarAsync(escopo, false, aberto);
        string[] esperadas = segunda is null ? [primeira] : [primeira, segunda];
        resultado.Errors.Select(erro => erro.Error.Code).Should().Equal(esperadas);
        await ConferirQueNaoLeuInscritosAsync();
    }

    [Fact]
    public async Task Gerar_InscricoesAbertas_RecusaSemLerInscritos()
    {
        Result<GeracaoDeEnvioDto> resultado = await GerarAsync("valido", true, true);
        resultado.Errors.Select(erro => erro.Error.Code).Should().Equal(NotasDoEnemErrorCodes.InscricoesEmAndamento);
        await ConferirQueNaoLeuInscritosAsync();
    }

    [Fact]
    public async Task Gerar_ForaDoPeriodoEInscricoesAbertas_RecusaPeloPeriodo()
    {
        _cenario.ProrrogarInscricoesAte(CenarioDoEnemDeTeste.DepoisDoEncerramento.AddDays(60));
        Result<GeracaoDeEnvioDto> resultado = await GerarAsync("valido", true, false, CenarioDoEnemDeTeste.DepoisDoEncerramento.AddDays(31));
        resultado.Errors.Select(erro => erro.Error.Code).Should().Equal(NotasDoEnemErrorCodes.ForaDoPeriodoDaFase, NotasDoEnemErrorCodes.InscricoesEmAndamento);
        await ConferirQueNaoLeuInscritosAsync();
    }

    [Fact]
    public async Task Gerar_ForaDoPeriodoELeiauteInvalido_RecusaNaOrdem()
    {
        Result<GeracaoDeEnvioDto> resultado = await GerarAsync("valido", false, false, CenarioDoEnemDeTeste.DepoisDoEncerramento.AddDays(31));
        resultado.Errors.Select(erro => erro.Error.Code).Should().Equal(NotasDoEnemErrorCodes.ForaDoPeriodoDaFase, NotasDoEnemErrorCodes.LeiauteIndisponivel);
        await ConferirQueNaoLeuInscritosAsync();
    }

    [Fact]
    public async Task Gerar_SemInscritos_RecusaDepoisDeLerIds()
    {
        Result<GeracaoDeEnvioDto> resultado = await GerarAsync("valido", true, false);
        resultado.Errors.Select(erro => erro.Error.Code).Should().Equal(NotasDoEnemErrorCodes.EdicaoSemInscritos);
        await _inscritos.Received(1).ListarIdsDasInscricoesAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
        await _inscritos.DidNotReceiveWithAnyArgs().ListarCpfsDasInscricoesAsync(default!, default);
    }

    [Fact]
    public async Task Gerar_MilEUmaInscricoes_GravaDuasPartes()
    {
        Guid[] ids = [.. Enumerable.Range(0, 1001).Select(_ => Guid.NewGuid()).Order()];
        _inscritos.ListarIdsDasInscricoesAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(ids);
        Result<GeracaoDeEnvioDto> resultado = await GerarAsync("valido", true, false);
        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.Partes.Select(parte => parte.TotalDeCpfs).Should().Equal(1000, 1);
        await _geracoes.Received(1).AdicionarAsync(Arg.Is<Unifesspa.UniPlus.Selecao.Domain.Entities.GeracaoDeEnvioAoInep>(
            geracao => geracao.Partes.Count == 2 && geracao.Partes[0].TotalDeCpfs == 1000 && geracao.Partes[1].TotalDeCpfs == 1), default);
        await _inscritos.DidNotReceiveWithAnyArgs().ListarCpfsDasInscricoesAsync(default!, default);
    }

    private async Task ConferirQueNaoLeuInscritosAsync()
    {
        await _inscritos.DidNotReceiveWithAnyArgs().ListarIdsDasInscricoesAsync(default, default!, default);
        await _inscritos.DidNotReceiveWithAnyArgs().ListarCpfsDasInscricoesAsync(default!, default);
    }

    private Task<Result<GeracaoDeEnvioDto>> GerarAsync(string escopo, bool leiauteValido, bool aberto, DateTimeOffset? instante = null)
    {
        Guid etapa = escopo == "etapa" ? Guid.NewGuid() : _cenario.EtapaDoEnem.Id;
        string edicao = escopo == "edicao" ? "2024" : "2025";
        GerarEnvioAoInepCommand command = new(_cenario.ProcessoId, etapa, edicao, _cenario.AtoAutorizado(), leiauteValido ? "INEP_ENEM_ENVIO" : "invalido", "v1");
        IUserContext usuario = Substitute.For<IUserContext>();
        usuario.UserId.Returns("conta-ficticia");
        DateTimeOffset agora = instante ?? (aberto ? DivulgacaoDeTeste.FimDoPeriodo : CenarioDoEnemDeTeste.DepoisDoEncerramento);
        GeracaoDoEnvioAoInep geracao = new(_cenario.Escopos(agora), _inscritos, _geracoes, usuario, new ResolvedorFusoDeTeste());
        return GerarEnvioAoInepCommandHandler.Handle(command, geracao, _cenario.Processos, Substitute.For<IUnitOfWork>(),
            new RelogioFixo(agora), NullLogger.Instance, CancellationToken.None);
    }
}
