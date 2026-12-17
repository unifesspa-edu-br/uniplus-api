namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.NotasDoEnem;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Application.DTOs.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Application.Queries.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class EnviosAoInepComRecebimentosTests
{
    private readonly CenarioDoEnemDeTeste _cenario = new("2025");
    private readonly IGeracaoDeEnvioAoInepRepository _geracoes = Substitute.For<IGeracaoDeEnvioAoInepRepository>();
    private readonly IRecebimentoDeParteDoEnvioRepository _recebimentos = Substitute.For<IRecebimentoDeParteDoEnvioRepository>();

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public async Task Consultas_RecebimentosNaMesmaParte_ContamUmaParte(int quantidade)
    {
        GeracaoDeEnvioAoInep envio = CriarEnvio();
        RecebimentoDeParteDoEnvio[] registros = CriarRecebimentos(envio, quantidade);
        _geracoes.ObterAsync(_cenario.ProcessoId, _cenario.EtapaSemEnem.Id, "2025", envio.Id, Arg.Any<CancellationToken>()).Returns(envio);
        _geracoes.ListarAsync(_cenario.ProcessoId, _cenario.EtapaSemEnem.Id, "2025", Arg.Any<CancellationToken>()).Returns([envio]);
        _recebimentos.ListarDosEnviosAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns(registros);
        Result<GeracaoDeEnvioDto> detalhe = await ObterEnvioAoInepQueryHandler.Handle(new(_cenario.ProcessoId, _cenario.EtapaSemEnem.Id, "2025", _cenario.VersaoId, envio.Id),
            Escopos(), new(_geracoes), _recebimentos, CancellationToken.None);
        Result<IReadOnlyList<GeracaoDeEnvioDto>> lista = await ListarEnviosAoInepQueryHandler.Handle(new(_cenario.ProcessoId, _cenario.EtapaSemEnem.Id, "2025", _cenario.VersaoId),
            Escopos(), _geracoes, _recebimentos, CancellationToken.None);
        Conferir(detalhe.Value!, registros);
        Conferir(lista.Value!.Single(), registros);
        await _recebimentos.Received(2).ListarDosEnviosAsync(Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Count == 1 && ids.Contains(envio.Id)), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void De_RecebimentosDaParte_MontaDadosEContaPartes(int quantidade)
    {
        GeracaoDeEnvioAoInep envio = CriarEnvio();
        RecebimentoDeParteDoEnvio[] registros = CriarRecebimentos(envio, quantidade);
        Conferir(GeracaoDeEnvioDto.De(envio, registros), registros);
    }

    private GeracaoDeEnvioAoInep CriarEnvio()
    {
        GeracaoDeEnvioAoInep envio = GeracaoDeEnvioAoInep.Registrar(
            new(_cenario.ProcessoId, _cenario.EtapaSemEnem.Id, "2025"), OrigemDoAtoDeTeste.Nova(), "codigo", "v1", new string('a', 64),
            new("conta", null, DateTimeOffset.UnixEpoch), [Guid.NewGuid()]);
        return envio;
    }

    private static RecebimentoDeParteDoEnvio[] CriarRecebimentos(GeracaoDeEnvioAoInep envio, int quantidade) =>
        [.. Enumerable.Range(0, quantidade).Select(indice => RecebimentoDeParteDoEnvio.Registrar(envio.Id, 1,
            Guid.NewGuid(), new("conta", null, DateTimeOffset.UnixEpoch.AddMinutes(indice))))];

    private static void Conferir(GeracaoDeEnvioDto resultado, RecebimentoDeParteDoEnvio[] registros)
    {
        resultado.TotalDePartes.Should().Be(1);
        resultado.PartesRecebidas.Should().Be(registros.Length == 0 ? 0 : 1);
        resultado.Partes.Should().ContainSingle().Which.Recebimentos.Should().BeEquivalentTo(
            registros.Select(registro => new RecebimentoDaParteDto(registro.Id, registro.ImportacaoId, registro.RecebidoEm)),
            opcoes => opcoes.WithStrictOrdering());
    }

    private ResolvedorDoEscopoDeNotasDoEnem Escopos() => _cenario.Escopos(CenarioDoEnemDeTeste.DepoisDoEncerramento);
}
