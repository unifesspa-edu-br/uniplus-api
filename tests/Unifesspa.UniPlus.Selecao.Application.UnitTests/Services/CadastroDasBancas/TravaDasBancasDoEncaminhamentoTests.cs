namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.CadastroDasBancas;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Selecao.Application.Services.CadastroDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>Quem encaminha bloqueia as bancas sempre na mesma ordem antes de ler quais estão encerradas.</summary>
public sealed class TravaDasBancasDoEncaminhamentoTests
{
    private static readonly Guid Processo = Guid.CreateVersion7();

    private readonly IComposicaoDaBancaRepository _composicoes = Substitute.For<IComposicaoDaBancaRepository>();
    private readonly ICadastroDaBancaRepository _cadastros = Substitute.For<ICadastroDaBancaRepository>();

    [Fact(DisplayName = "Cada banca é bloqueada uma vez, na ordem do identificador, e só depois se lê quais estão encerradas")]
    public async Task Trava_NaOrdemDoIdentificador()
    {
        (Guid primeira, Guid segunda) = (new("00000000-0000-0000-0000-000000000001"), new("00000000-0000-0000-0000-000000000002"));
        _cadastros.ListarEncerradasAsync(default, default!, default).ReturnsForAnyArgs(new HashSet<Guid> { segunda });

        IReadOnlySet<Guid> encerradas = await Sob().TravarELerEncerradasAsync(Processo, [segunda, primeira, segunda], CancellationToken.None);

        encerradas.Should().Equal(segunda);
        Received.InOrder(() =>
        {
            _ = _composicoes.TravarParaDecidirAsync(Processo, primeira, Arg.Any<CancellationToken>());
            _ = _composicoes.TravarParaDecidirAsync(Processo, segunda, Arg.Any<CancellationToken>());
            _ = _cadastros.ListarEncerradasAsync(Processo, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>());
        });
        await _composicoes.Received(2).TravarParaDecidirAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Sem banca informada, nada é bloqueado nem lido")]
    public async Task SemBanca_NaoLe()
    {
        IReadOnlySet<Guid> encerradas = await Sob().TravarELerEncerradasAsync(Processo, [], CancellationToken.None);

        encerradas.Should().BeEmpty();
        _composicoes.ReceivedCalls().Should().BeEmpty();
        _cadastros.ReceivedCalls().Should().BeEmpty();
    }

    private CadastroDaBancaSobTrava Sob() => new(null!, _composicoes, _cadastros);
}
