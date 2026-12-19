namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.NotasDoEnem;

using System.Text;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Application.DTOs.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Application.Queries.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Application.Services.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Leiautes;

public sealed class ObterArquivoDaParteDoEnvioAoInepQueryHandlerTests
{
    private readonly CenarioDoEnemDeTeste _cenario = new("2025");
    private readonly IGeracaoDeEnvioAoInepRepository _geracoes = Substitute.For<IGeracaoDeEnvioAoInepRepository>();
    private readonly IInscritosDaEdicaoDoEnem _inscritos = Substitute.For<IInscritosDaEdicaoDoEnem>();

    [Fact]
    public async Task Obter_ParteExistente_MantemOrdemDoLeitorENomeiaArquivo()
    {
        GeracaoDeEnvioAoInep envio = PrepararEnvio();
        _inscritos.ListarCpfsDasInscricoesAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new[] { "22222222222", "11111111111" });
        Result<ArquivoDaParteDoEnvioDto> resultado = await ObterAsync(envio.Id, 1);
        resultado.IsSuccess.Should().BeTrue();
        Encoding.UTF8.GetString(resultado.Value!.Conteudo).Should().Be("22222222222\n11111111111\n");
        resultado.Value.NomeSugerido.Should().Be("envio-inep-enem-2025-parte-1.txt");
    }

    [Fact]
    public async Task Obter_EdicaoComCaracteresEspeciais_NomeSeguro()
    {
        GeracaoDeEnvioAoInep envio = PrepararEnvio();
        _geracoes.ObterAsync(_cenario.ProcessoId, _cenario.EtapaSemEnem.Id, "2025/á", envio.Id, Arg.Any<CancellationToken>()).Returns(envio);
        ArquivoDaParteDoEnvioAoInep arquivo = new(new(_geracoes), _inscritos);
        Result<ArquivoDaParteDoEnvioDto> resultado = await arquivo.ObterAsync(
            new(_cenario.ProcessoId, _cenario.EtapaSemEnem.Id, "2025/á", _cenario.AtoAutorizado(), envio.Id, 1), default);
        resultado.Value!.NomeSugerido.Should().Be("envio-inep-enem-2025__-parte-1.txt");
    }

    [Fact]
    public async Task Obter_EnvioAusente_Recusa() =>
        (await ObterAsync(Guid.NewGuid(), 1)).Error!.Code.Should().Be(NotasDoEnemErrorCodes.EnvioAoInepNaoEncontrado);

    [Fact]
    public async Task Obter_ForaDoPeriodo_RecusaSemConsultarEnvio()
    {
        DateTimeOffset agora = CenarioDoEnemDeTeste.DepoisDoEncerramento.AddDays(31);
        Result<ArquivoDaParteDoEnvioDto> resultado = await ObterArquivoDaParteDoEnvioAoInepQueryHandler.Handle(
            new(_cenario.ProcessoId, _cenario.EtapaDoEnem.Id, "2025", _cenario.AtoAutorizado(), Guid.NewGuid(), 1),
            _cenario.Escopos(agora), new(new(_geracoes), _inscritos), new RelogioFixo(agora), default);
        resultado.Error!.Code.Should().Be(NotasDoEnemErrorCodes.ForaDoPeriodoDaFase);
        await _geracoes.DidNotReceiveWithAnyArgs().ObterAsync(default, default, default!, default, default);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(2)]
    public async Task Obter_ParteInexistente_RecusaSemLerCpf(int numero)
    {
        GeracaoDeEnvioAoInep envio = PrepararEnvio();
        (await ObterAsync(envio.Id, numero)).Error!.Code.Should().Be(NotasDoEnemErrorCodes.ParteDoEnvioNaoEncontrada);
        await NaoLeuCpfAsync();
    }

    [Theory]
    [InlineData("ausente", false)]
    [InlineData(CatalogoDeLeiautesDoInep.CodigoDoEnvioDoEnem, true)]
    public async Task Obter_LeiauteAusenteOuHashDivergente_RecusaSemLerCpf(string codigo, bool alterarHash)
    {
        GeracaoDeEnvioAoInep envio = PrepararEnvio(codigo, alterarHash);
        (await ObterAsync(envio.Id, 1)).Error!.Code.Should().Be(NotasDoEnemErrorCodes.LeiauteIndisponivel);
        await NaoLeuCpfAsync();
    }

    [Fact]
    public async Task Obter_EscopoRecusado_NaoConsultaEnvio()
    {
        Guid etapa = Guid.NewGuid();
        ResolvedorDoEscopoDeNotasDoEnem escopos = _cenario.Escopos(CenarioDoEnemDeTeste.DepoisDoEncerramento);
        Result<EscopoDeNotasDoEnem> esperado = await escopos.ResolverAsync(_cenario.ProcessoId, etapa, "2025", _cenario.VersaoId, exigeNotaDoEnem: false, default);
        Result<ArquivoDaParteDoEnvioDto> resultado = await ObterAsync(Guid.NewGuid(), 1, etapa);
        resultado.Error.Should().Be(esperado.Error);
        await _geracoes.DidNotReceiveWithAnyArgs().ObterAsync(default, default, default!, default, default);
    }

    private GeracaoDeEnvioAoInep PrepararEnvio(string codigo = CatalogoDeLeiautesDoInep.CodigoDoEnvioDoEnem,
        bool alterarHash = false)
    {
        string hash = alterarHash ? new string('a', 64) : CatalogoDeLeiautesDoInep.EnemEnvioV1.Hash;
        GeracaoDeEnvioAoInep envio = GeracaoDeEnvioAoInep.Registrar(
            new(_cenario.ProcessoId, _cenario.EtapaSemEnem.Id, "2025"), OrigemDoAtoDeTeste.Nova(), codigo, "v1", hash,
            new("conta", null, DateTimeOffset.UnixEpoch), [Guid.NewGuid()]);
        _geracoes.ObterAsync(_cenario.ProcessoId, _cenario.EtapaSemEnem.Id, "2025", envio.Id, Arg.Any<CancellationToken>()).Returns(envio);
        return envio;
    }

    private Task<IReadOnlyList<string>> NaoLeuCpfAsync() => _inscritos.DidNotReceiveWithAnyArgs().ListarCpfsDasInscricoesAsync(default!, default);

    private Task<Result<ArquivoDaParteDoEnvioDto>> ObterAsync(Guid envio, int numero, Guid? etapa = null) =>
        ObterArquivoDaParteDoEnvioAoInepQueryHandler.Handle(new(_cenario.ProcessoId, etapa ?? _cenario.EtapaSemEnem.Id, "2025", _cenario.AtoAutorizado(), envio, numero),
            _cenario.Escopos(CenarioDoEnemDeTeste.DepoisDoEncerramento), new(new(_geracoes), _inscritos), new RelogioFixo(CenarioDoEnemDeTeste.DepoisDoEncerramento), default);
}
