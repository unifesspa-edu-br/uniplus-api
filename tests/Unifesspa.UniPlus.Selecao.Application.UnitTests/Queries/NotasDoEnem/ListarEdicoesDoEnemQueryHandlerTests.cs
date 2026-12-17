namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.NotasDoEnem;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Application.DTOs.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Application.Queries.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class ListarEdicoesDoEnemQueryHandlerTests
{
    private readonly ILeitorDasEdicoesDoEnem _leitor = Substitute.For<ILeitorDasEdicoesDoEnem>();

    private Task<Result<IReadOnlyList<EdicaoDoEnemDto>>> Consultar(CenarioDoEnemDeTeste cenario, Guid etapa) =>
        ListarEdicoesDoEnemQueryHandler.Handle(new(cenario.ProcessoId, etapa),
            cenario.Escopos(CenarioDoEnemDeTeste.DepoisDoEncerramento), _leitor, CancellationToken.None);

    [Fact]
    public async Task Handle_EdicoesDeclaradas_ConsultaUmaVezEMantemOrdem()
    {
        CenarioDoEnemDeTeste cenario = new("2025", "2024");
        _leitor.ResumirAsync(cenario.ProcessoId, cenario.EtapaDoEnem.Id, Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>())
            .Returns([new ResumoDaEdicaoDoEnem("2024", 1, null, 0, 0), new ResumoDaEdicaoDoEnem("2025", 0, null, 0, 0)]);
        Result<IReadOnlyList<EdicaoDoEnemDto>> resultado = await Consultar(cenario, cenario.EtapaDoEnem.Id);
        resultado.Value!.Select(e => e.Edicao).Should().Equal("2025", "2024");
        resultado.Value!.Select(e => e.Situacao).Should().Equal(SituacaoDaConsultaAoInepDto.NaoExigida, SituacaoDaConsultaAoInepDto.PorFazer);
        await _leitor.Received(1).ResumirAsync(cenario.ProcessoId, cenario.EtapaDoEnem.Id,
            Arg.Is<IReadOnlyCollection<string>>(c => c.SequenceEqual(new[] { "2025", "2024" })), Arg.Any<CancellationToken>());
        cenario.ProcessoVivoNaoFoiConsultado();
    }

    [Theory]
    [InlineData(0, 0, SituacaoDaConsultaAoInepDto.NaoExigida)]
    [InlineData(1, 0, SituacaoDaConsultaAoInepDto.RetornoAguardado)]
    [InlineData(1, 2, SituacaoDaConsultaAoInepDto.Concluida)]
    public async Task Handle_RetornosPorEdicao_CalculaSituacao(int inscricoes, int partes, SituacaoDaConsultaAoInepDto esperada)
    {
        CenarioDoEnemDeTeste cenario = new("2025");
        ResumoDoUltimoEnvio envio = new(Guid.NewGuid(), CenarioDoEnemDeTeste.DepoisDoEncerramento, 1, 2);
        _leitor.ResumirAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>())
            .Returns([new ResumoDaEdicaoDoEnem("2025", inscricoes, envio, partes, 3)]);
        EdicaoDoEnemDto item = (await Consultar(cenario, cenario.EtapaDoEnem.Id)).Value!.Single();
        item.Situacao.Should().Be(esperada);
        item.UltimoEnvio!.GeradoDepoisDoEncerramento.Should().BeTrue();
        item.TotalDeOcorrencias.Should().Be(3);
    }

    [Theory]
    [InlineData(SituacaoDaConsultaAoInepDto.NaoExigida, "\"NAO_EXIGIDA\"")]
    [InlineData(SituacaoDaConsultaAoInepDto.PorFazer, "\"POR_FAZER\"")]
    [InlineData(SituacaoDaConsultaAoInepDto.RetornoAguardado, "\"RETORNO_AGUARDADO\"")]
    [InlineData(SituacaoDaConsultaAoInepDto.Concluida, "\"CONCLUIDA\"")]
    public void Serializar_Situacao_UsaCodigoDoContrato(SituacaoDaConsultaAoInepDto situacao, string codigo) =>
        System.Text.Json.JsonSerializer.Serialize(situacao).Should().Be(codigo);

    [Fact]
    public async Task Handle_InscricaoProrrogada_RetornaPorFazer()
    {
        CenarioDoEnemDeTeste cenario = new("2025");
        cenario.ProrrogarInscricoesAte(CenarioDoEnemDeTeste.DepoisDoEncerramento.AddDays(1));
        _leitor.ResumirAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>())
            .Returns([new ResumoDaEdicaoDoEnem("2025", 1, new(Guid.NewGuid(), CenarioDoEnemDeTeste.DepoisDoEncerramento, 1, 1), 1, 0)]);
        EdicaoDoEnemDto item = (await Consultar(cenario, cenario.EtapaDoEnem.Id)).Value!.Single();
        item.Situacao.Should().Be(SituacaoDaConsultaAoInepDto.PorFazer);
        item.UltimoEnvio!.GeradoDepoisDoEncerramento.Should().BeFalse();
    }

    [Theory]
    [InlineData(0, SituacaoDaConsultaAoInepDto.NaoExigida)]
    [InlineData(1, SituacaoDaConsultaAoInepDto.PorFazer)]
    public async Task Handle_SemInscricaoPeloSistema_EncerramentoNulo(int total, SituacaoDaConsultaAoInepDto esperada)
    {
        CenarioDoEnemDeTeste cenario = new(true, "2025");
        _leitor.ResumirAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>())
            .Returns([new ResumoDaEdicaoDoEnem("2025", total, null, 0, 0)]);
        EdicaoDoEnemDto item = (await Consultar(cenario, cenario.EtapaDoEnem.Id)).Value!.Single();
        item.EncerramentoDasInscricoes.Should().BeNull();
        item.Situacao.Should().Be(esperada);
    }

    [Theory]
    [InlineData(true, NotasDoEnemErrorCodes.EtapaNaoEncontrada)]
    [InlineData(false, NotasDoEnemErrorCodes.EtapaSemNotaDoEnem)]
    public async Task Handle_EtapaInvalida_RetornaErro(bool inexistente, string codigo)
    {
        CenarioDoEnemDeTeste cenario = new("2025");
        Result<IReadOnlyList<EdicaoDoEnemDto>> resultado = await Consultar(cenario,
            inexistente ? Guid.NewGuid() : cenario.EtapaSemEnem.Id);
        resultado.Error!.Code.Should().Be(codigo);
        await _leitor.DidNotReceiveWithAnyArgs().ResumirAsync(default, default, default!, default);
    }
}
