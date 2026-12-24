namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.NotasDoEnem;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Application.Services.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Testes.Compartilhado.ArquivoDoInepSintetico;

public sealed class PreparacaoDaImportacaoDeNotasTests
{
    private readonly CenarioDoEnemDeTeste _cenario = new("2025");
    private readonly IIndiceCegoDoCpf _indices = Substitute.For<IIndiceCegoDoCpf>();
    private readonly IGeracaoDeEnvioAoInepRepository _geracoes = Substitute.For<IGeracaoDeEnvioAoInepRepository>();
    private readonly IInscritosDaEdicaoDoEnem _inscritos = Substitute.For<IInscritosDaEdicaoDoEnem>();
    private readonly IResolvedorFusoInstitucional _fuso = Substitute.For<IResolvedorFusoInstitucional>();

    private PreparacaoDaImportacaoDeNotas Preparacao() => Preparacao(CenarioDoEnemDeTeste.DepoisDoEncerramento);

    private PreparacaoDaImportacaoDeNotas Preparacao(DateTimeOffset agora) => new(_cenario.Escopos(agora), _indices, _fuso, new RelogioFixo(agora),
        new(_geracoes), _inscritos, new(Substitute.For<ILoteDeNotasDoEnemRepository>(), Substitute.For<IRecebimentoDeParteDoEnvioRepository>(), _geracoes, _cenario.Preliminar()));

    private ImportarNotasDoEnemCommand Comando(Guid etapa, string leiaute, string? envio, string? parte) =>
        new(_cenario.ProcessoId, etapa, "2025", _cenario.AtoAutorizado(), leiaute, "v1", Bytes([Linha(PersonasDeTeste.Candidatas[0], 1)]), new(envio, parte));

    [Fact]
    public async Task PrepararAsync_ParteAusenteEEscopoInvalido_AcumulaESaltaEncerramento()
    {
        Result<ImportacaoDeNotasPreparada> resultado = await Preparacao().PrepararAsync(
            Comando(_cenario.EtapaSemEnem.Id, "INEP_ENEM_RETORNO", null, null), CancellationToken.None);
        resultado.Errors.Select(e => (e.Error.Code, e.Field)).Should().Equal(
            (NotasDoEnemErrorCodes.ParteDoEnvioNaoInformada, "envioId"),
            (NotasDoEnemErrorCodes.ParteDoEnvioNaoInformada, "numeroDaParte"), (NotasDoEnemErrorCodes.EtapaSemNotaDoEnem, null));
        _fuso.DidNotReceive().Resolver();
        await _indices.DidNotReceiveWithAnyArgs().CalcularAsync(default!, default);
    }

    [Fact]
    public async Task PrepararAsync_ParteAusenteELeiauteInvalido_AcumulaSemCalcularIndices()
    {
        _fuso.Resolver().Returns(Result<TimeZoneInfo>.Success(TimeZoneInfo.Utc));
        Result<ImportacaoDeNotasPreparada> resultado = await Preparacao().PrepararAsync(
            Comando(_cenario.EtapaDoEnem.Id, "invalido", null, null), CancellationToken.None);
        resultado.Errors.Select(e => (e.Error.Code, e.Field)).Should().Equal(
            (NotasDoEnemErrorCodes.ParteDoEnvioNaoInformada, "envioId"),
            (NotasDoEnemErrorCodes.ParteDoEnvioNaoInformada, "numeroDaParte"), (NotasDoEnemErrorCodes.LeiauteIndisponivel, null));
        await _indices.DidNotReceiveWithAnyArgs().CalcularAsync(default!, default);
    }

    [Fact]
    public async Task PrepararAsync_EscopoInvalidoEArquivoVazio_AcumulaEstrutura()
    {
        ImportarNotasDoEnemCommand comando = Comando(_cenario.EtapaSemEnem.Id, "INEP_ENEM_RETORNO", null, null) with { Conteudo = [] };
        Result<ImportacaoDeNotasPreparada> resultado = await Preparacao().PrepararAsync(comando, CancellationToken.None);
        resultado.Errors.Select(e => (e.Error.Code, e.Field)).Should().Equal(
            (NotasDoEnemErrorCodes.ParteDoEnvioNaoInformada, "envioId"),
            (NotasDoEnemErrorCodes.ParteDoEnvioNaoInformada, "numeroDaParte"),
            (NotasDoEnemErrorCodes.EtapaSemNotaDoEnem, null), (NotasDoEnemErrorCodes.ArquivoVazio, null));
        await _indices.DidNotReceiveWithAnyArgs().CalcularAsync(default!, default);
    }

    [Fact(DisplayName = "a configuração mudada vale mais que a parte, o leiaute e o arquivo inválidos: devolve só ela, sem ler a parte nem o arquivo")]
    public async Task PrepararAsync_ConfiguracaoMudouEParteLeiauteEArquivoInvalidos_DevolveSoConfiguracaoMudou()
    {
        _cenario.PublicarRetificacao(CenarioDoEnemDeTeste.DepoisDoEncerramento, DivulgacaoDeTeste.FimDoPeriodo);
        ImportarNotasDoEnemCommand comando = Comando(_cenario.EtapaDoEnem.Id, "invalido", null, null) with { Conteudo = [] };

        Result<ImportacaoDeNotasPreparada> resultado = await Preparacao().PrepararAsync(comando, CancellationToken.None);

        resultado.Errors.Select(e => (e.Error.Code, e.Field)).Should().Equal((AtoDaBancaErrorCodes.ConfiguracaoMudou, (string?)null));
        _fuso.DidNotReceive().Resolver();
        await _geracoes.DidNotReceiveWithAnyArgs().ObterAsync(default, default, default!, default, default);
        await _indices.DidNotReceiveWithAnyArgs().CalcularAsync(default!, default);
    }

    [Fact]
    public async Task PrepararAsync_SemRecusas_CalculaIndicesEConservaParte()
    {
        _fuso.Resolver().Returns(Result<TimeZoneInfo>.Success(TimeZoneInfo.Utc));
        _indices.CalcularAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<string, IndiceCegoDoCpf>());
        Guid envio = ConfigurarEnvio();
        Result<ImportacaoDeNotasPreparada> resultado = await Preparacao().PrepararAsync(
            Comando(_cenario.EtapaDoEnem.Id, "INEP_ENEM_RETORNO", envio.ToString(), "1"), CancellationToken.None);
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        resultado.Value!.Parte.Should().Be(new ParteInformadaDoRetorno(envio, 1));
        await _indices.Received(1).CalcularAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task PrepararAsync_ForaDoPeriodoEInscricoesAbertas_RecusaPeloPeriodo()
    {
        DateTimeOffset agora = CenarioDoEnemDeTeste.DepoisDoEncerramento.AddDays(31);
        _cenario.ProrrogarInscricoesAte(agora.AddDays(1));
        _fuso.Resolver().Returns(Result<TimeZoneInfo>.Success(TimeZoneInfo.Utc));
        Result<ImportacaoDeNotasPreparada> resultado = await Preparacao(agora).PrepararAsync(
            Comando(_cenario.EtapaDoEnem.Id, "INEP_ENEM_RETORNO", ConfigurarEnvio().ToString(), "1"), CancellationToken.None);
        resultado.Errors.Select(erro => erro.Error.Code).Should().Equal(NotasDoEnemErrorCodes.ForaDoPeriodoDaFase, NotasDoEnemErrorCodes.InscricoesEmAndamento);
    }
    private Guid ConfigurarEnvio()
    {
        Guid inscricao = Guid.NewGuid();
        GeracaoDeEnvioAoInep geracao = GeracaoDeEnvioAoInep.Registrar(
            new(_cenario.ProcessoId, _cenario.EtapaDoEnem.Id, "2025"), OrigemDoAtoDeTeste.Nova(), "envio", "v1", new string('a', 64),
            new("teste", null, DateTimeOffset.UtcNow), [inscricao]);
        Guid envio = geracao.Id;
        _geracoes.ObterAsync(_cenario.ProcessoId, _cenario.EtapaDoEnem.Id, "2025", envio, Arg.Any<CancellationToken>()).Returns(geracao);
        _geracoes.ObterIdDoEnvioAtualAsync(_cenario.ProcessoId, _cenario.EtapaDoEnem.Id, "2025", Arg.Any<CancellationToken>()).Returns(envio);
        return envio;
    }

}
