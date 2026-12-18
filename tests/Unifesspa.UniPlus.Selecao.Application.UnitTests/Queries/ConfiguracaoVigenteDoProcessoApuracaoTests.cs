namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

public sealed class ConfiguracaoVigenteDoProcessoApuracaoTests
{
    private readonly CenarioDosProdutosPrevistos _cenario = new();

    [Fact]
    public async Task LerPorNumeroAsync_VersaoExistente_RetornaConfiguracaoEDadosPublicados()
    {
        _cenario.Cronograma([]);
        VersaoConfiguracao versao = (await _cenario.Processos.ObterVersaoVigenteAsync(_cenario.ProcessoId, CenarioDosProdutosPrevistos.Agora, CancellationToken.None))!;
        _cenario.Processos.ObterVersaoPorNumeroAsync(_cenario.ProcessoId, versao.NumeroVersao, Arg.Any<CancellationToken>()).Returns(versao);
        ConfiguracaoVigente esperada = await _cenario.VigenteAsync();

        Result<ConfiguracaoVigente> resultado = await new ConfiguracaoVigenteDoProcesso(_cenario.Processos, _cenario.Codecs)
            .LerPorNumeroAsync(_cenario.ProcessoId, versao.NumeroVersao, CancellationToken.None);

        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.Configuracao.Should().BeSameAs(esperada.Configuracao);
        resultado.Value.Dados.Should().BeSameAs(esperada.Dados);
    }

    [Fact]
    public async Task LerPorNumeroAsync_VersaoExistente_IdentificaAVersaoLida()
    {
        _cenario.Cronograma([]);
        VersaoConfiguracao versao = (await _cenario.Processos.ObterVersaoVigenteAsync(_cenario.ProcessoId, CenarioDosProdutosPrevistos.Agora, CancellationToken.None))!;
        _cenario.Processos.ObterVersaoPorNumeroAsync(_cenario.ProcessoId, versao.NumeroVersao, Arg.Any<CancellationToken>()).Returns(versao);

        Result<ConfiguracaoVigente> resultado = await new ConfiguracaoVigenteDoProcesso(_cenario.Processos, _cenario.Codecs)
            .LerPorNumeroAsync(_cenario.ProcessoId, versao.NumeroVersao, CancellationToken.None);

        resultado.Value!.VersaoConfiguracaoId.Should().Be(versao.Id);
        resultado.Value.NumeroDaVersao.Should().Be(versao.NumeroVersao);
    }

    [Fact]
    public async Task LerAsync_VersaoVigente_IdentificaAVersaoLida()
    {
        _cenario.Cronograma([]);
        VersaoConfiguracao versao = (await _cenario.Processos.ObterVersaoVigenteAsync(_cenario.ProcessoId, CenarioDosProdutosPrevistos.Agora, CancellationToken.None))!;

        Result<ConfiguracaoVigente> resultado = await new ConfiguracaoVigenteDoProcesso(_cenario.Processos, _cenario.Codecs)
            .LerAsync(_cenario.ProcessoId, CenarioDosProdutosPrevistos.Agora, CancellationToken.None);

        resultado.Value!.VersaoConfiguracaoId.Should().Be(versao.Id);
    }

    [Fact]
    public async Task LerPorNumeroAsync_VersaoAusenteEmProcessoExistente_RecusaVersaoNaoEncontrada()
    {
        Result<ConfiguracaoVigente> resultado = await new ConfiguracaoVigenteDoProcesso(_cenario.Processos, _cenario.Codecs)
            .LerPorNumeroAsync(_cenario.ProcessoId, 42, CancellationToken.None);

        resultado.Error!.Code.Should().Be("ProcessoSeletivo.VersaoNaoEncontrada");
    }

    [Fact]
    public async Task LerPorNumeroAsync_ProcessoAusente_RecusaProcessoNaoEncontrado()
    {
        Guid processoId = Guid.NewGuid();
        Result<ConfiguracaoVigente> resultado = await new ConfiguracaoVigenteDoProcesso(_cenario.Processos, _cenario.Codecs)
            .LerPorNumeroAsync(processoId, 42, CancellationToken.None);

        resultado.Error!.Code.Should().Be(AcessoAoProcesso.NaoEncontrado().Code);
    }
}
