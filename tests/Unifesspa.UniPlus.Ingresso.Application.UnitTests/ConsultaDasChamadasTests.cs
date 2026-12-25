namespace Unifesspa.UniPlus.Ingresso.Application.UnitTests;

using AwesomeAssertions;

using Microsoft.Extensions.Time.Testing;

using NSubstitute;

using Unifesspa.UniPlus.Ingresso.Application.DTOs;
using Unifesspa.UniPlus.Ingresso.Application.Services.Chamadas;
using Unifesspa.UniPlus.Ingresso.Domain.Errors;
using Unifesspa.UniPlus.Ingresso.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Contracts;

public sealed class ConsultaDasChamadasTests
{
    private static readonly DateTimeOffset Agora = new(2027, 2, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid Processo = Guid.CreateVersion7();
    private static readonly Guid Fase = Guid.CreateVersion7();
    private static readonly ChaveLocal Chave = ChaveLocal.Criar("habilitacao").Value;
    private static readonly ResumoDaChamada Chamada = new(
        Guid.CreateVersion7(), 1, Agora, Agora.AddDays(1), Agora.AddDays(5), 40);

    private readonly IFaseNaVersaoVigente _fases = Substitute.For<IFaseNaVersaoVigente>();
    private readonly IChamadasDaFaseReader _chamadas = Substitute.For<IChamadasDaFaseReader>();

    public ConsultaDasChamadasTests()
    {
        _fases.LerAsync(Processo, Fase, Agora, Arg.Any<CancellationToken>()).Returns(Result<FaseNaVersaoVigente>.Success(
            new FaseNaVersaoVigente(Chave, true, Guid.CreateVersion7(), [], null, false)));
        _chamadas.ListarAsync(Processo, Chave, Arg.Any<CancellationToken>()).Returns([Chamada]);
        _chamadas.ObterAsync(Chamada.Id, Processo, Chave, Arg.Any<CancellationToken>()).Returns(Chamada);
        _chamadas.ListarProrrogacoesAsync(Chamada.Id, Arg.Any<CancellationToken>()).Returns([]);
    }

    [Fact(DisplayName = "A lista traz as chamadas da fase com o total, sem ler as convocações")]
    public async Task Listar_FaseComChamada_DevolveOsResumos()
    {
        Result<IReadOnlyList<ChamadaDto>> resultado = await Consulta().ListarAsync(Processo, Fase, CancellationToken.None);

        resultado.Value.Should().ContainSingle().Which.TotalDeConvocados.Should().Be(40);
        await _chamadas.DidNotReceiveWithAnyArgs().ListarConvocadosAsync(default, default, default, default, default, default);
    }

    [Fact(DisplayName = "A chamada que a fase não tem não existe, e os adiamentos dela não são lidos")]
    public async Task Obter_ChamadaDeOutraFase_NaoEncontrada()
    {
        Result<ChamadaDetalhadaDto> resultado = await Consulta()
            .ObterAsync(Processo, Fase, Guid.CreateVersion7(), CancellationToken.None);

        resultado.Error!.Code.Should().Be(ChamadaErrorCodes.NaoEncontrada);
        await _chamadas.DidNotReceiveWithAnyArgs().ListarProrrogacoesAsync(default, default);
    }

    [Fact(DisplayName = "A fase que não se lê na versão vigente é recusada sem ler chamada")]
    public async Task Listar_FaseInexistente_Recusa()
    {
        _fases.LerAsync(Processo, Fase, Agora, Arg.Any<CancellationToken>()).Returns(
            Result<FaseNaVersaoVigente>.Failure(new DomainError("ProcessoSeletivo.NaoEncontrado", "Processo não encontrado.")));

        Result<IReadOnlyList<ChamadaDto>> resultado = await Consulta().ListarAsync(Processo, Fase, CancellationToken.None);

        resultado.Error!.Code.Should().Be("ProcessoSeletivo.NaoEncontrado");
        _chamadas.ReceivedCalls().Should().BeEmpty();
    }

    private ConsultaDasChamadas Consulta() => new(_fases, _chamadas, new FakeTimeProvider(Agora));
}
