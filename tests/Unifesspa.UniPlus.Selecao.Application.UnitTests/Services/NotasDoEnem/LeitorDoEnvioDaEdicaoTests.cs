namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.NotasDoEnem;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class LeitorDoEnvioDaEdicaoTests
{
    private readonly IGeracaoDeEnvioAoInepRepository _geracoes = Substitute.For<IGeracaoDeEnvioAoInepRepository>();
    private readonly Guid _processo = Guid.NewGuid();
    private readonly Guid _etapa = Guid.NewGuid();

    [Fact]
    public async Task ObterEnvioAsync_EnvioInexistente_Recusa()
    {
        Result<GeracaoDeEnvioAoInep> resultado = await new LeitorDoEnvioDaEdicao(_geracoes).ObterEnvioAsync(_processo, _etapa, "2025", Guid.NewGuid(), CancellationToken.None);
        resultado.Error!.Code.Should().Be(NotasDoEnemErrorCodes.EnvioAoInepNaoEncontrado);
        resultado.Error.Message.Should().Be("O envio informado não pertence a esta edição do processo.");
    }

    [Fact]
    public async Task ObterEnvioAsync_EnvioDeOutraEdicao_Recusa()
    {
        GeracaoDeEnvioAoInep envio = CriarEnvio([Guid.NewGuid()]);
        Result<GeracaoDeEnvioAoInep> resultado = await new LeitorDoEnvioDaEdicao(_geracoes).ObterEnvioAsync(_processo, _etapa, "2026", envio.Id, CancellationToken.None);
        resultado.Error!.Code.Should().Be(NotasDoEnemErrorCodes.EnvioAoInepNaoEncontrado);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(2)]
    public async Task ObterParteAsync_NumeroInexistente_Recusa(int numero)
    {
        GeracaoDeEnvioAoInep envio = CriarEnvio([Guid.NewGuid()]);
        Result<ParteDoEnvioLida> resultado = await new LeitorDoEnvioDaEdicao(_geracoes).ObterParteAsync(_processo, _etapa, "2025", envio.Id, numero, CancellationToken.None);
        resultado.Error!.Code.Should().Be(NotasDoEnemErrorCodes.ParteDoEnvioNaoEncontrada);
        resultado.Error.Message.Should().Be("A parte informada não foi encontrada.");
    }

    [Fact]
    public async Task ObterParteAsync_ParteValida_DevolveEnvioEIdsEmOrdem()
    {
        Guid[] ids = [.. new[] { Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid() }.Order()];
        GeracaoDeEnvioAoInep envio = CriarEnvio(ids);
        Result<ParteDoEnvioLida> resultado = await new LeitorDoEnvioDaEdicao(_geracoes).ObterParteAsync(_processo, _etapa, "2025", envio.Id, 1, CancellationToken.None);
        resultado.Value!.Envio.Should().BeSameAs(envio);
        resultado.Value.InscricaoIds.Should().Equal(ids);
    }

    private GeracaoDeEnvioAoInep CriarEnvio(Guid[] ids)
    {
        GeracaoDeEnvioAoInep envio = GeracaoDeEnvioAoInep.Registrar(new EdicaoDoEnemDaEtapa(_processo, _etapa, "2025"),
            "codigo", "v1", new string('a', 64), new AutoriaDoRegistro("conta", null, DateTimeOffset.UnixEpoch), ids.Length);
        envio.DividirEmPartes(ids);
        _geracoes.ObterAsync(_processo, _etapa, "2025", envio.Id, Arg.Any<CancellationToken>()).Returns(envio);
        return envio;
    }
}
