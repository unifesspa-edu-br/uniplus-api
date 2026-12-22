namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AcessoPelaBanca;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

public sealed class ConferenciaDaVersaoDoAtoTests
{
    private readonly CenarioDosProdutosPrevistos _cenario = new();

    public ConferenciaDaVersaoDoAtoTests() => _cenario.Cronograma([]);

    [Fact]
    public async Task ConferirAsync_VersaoDoAtoEmVigor_DevolveAConfiguracao()
    {
        Guid versao = (await _cenario.VigenteAsync()).VersaoConfiguracaoId;

        Result<ConfiguracaoVigente> resultado = await ConferirAsync(versao);

        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.VersaoConfiguracaoId.Should().Be(versao);
    }

    [Fact]
    public async Task ConferirAsync_OutraVersaoEmVigor_RecusaConfiguracaoMudou()
    {
        Result<ConfiguracaoVigente> resultado = await ConferirAsync(Guid.NewGuid());

        resultado.Error!.Code.Should().Be(AtoDaBancaErrorCodes.ConfiguracaoMudou);
    }

    [Fact]
    public async Task ConferirAsync_FalhaNaLeituraDaConfiguracao_RecusaConfiguracaoMudou()
    {
        Guid versao = (await _cenario.VigenteAsync()).VersaoConfiguracaoId;
        _cenario.Codecs.LeAVersao(CenarioDosProdutosPrevistos.Versao).Returns(false);

        Result<ConfiguracaoVigente> resultado = await ConferirAsync(versao);

        resultado.Error!.Code.Should().Be(AtoDaBancaErrorCodes.ConfiguracaoMudou);
    }

    private Task<Result<ConfiguracaoVigente>> ConferirAsync(Guid versaoDoAto)
    {
        Guid fase = Guid.NewGuid();
        AtoAutorizadoDaBanca ato = new(versaoDoAto, new UnidadeDaFase(fase, Guid.NewGuid()), Guid.NewGuid(),
            VinculosDaBanca.From(fase, Guid.NewGuid(), null, versaoDoAto).Value!);
        ConferenciaDaVersaoDoAto conferencia = new(new(_cenario.Processos, _cenario.Codecs));
        return conferencia.ConferirAsync(ato, _cenario.ProcessoId, CenarioDosProdutosPrevistos.Agora, CancellationToken.None);
    }
}
