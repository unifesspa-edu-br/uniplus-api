namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;

public sealed class BloqueioDoProcessoSeletivoTests
{
    private readonly CenarioDoDocumentoAPublicar _cenario = new();

    private Task<bool> Bloquear() => _cenario.Bloqueio.BloquearCompartilhadoSeExisteAsync(_cenario.ProcessoId, CancellationToken.None);

    [Fact(DisplayName = "O rascunho existente é o dono e o processo nem é consultado")]
    public async Task RascunhoExistente_EODono()
    {
        _cenario.ComRascunhoComoDono();

        (await Bloquear()).Should().BeTrue();
        await _cenario.Processos.DidNotReceiveWithAnyArgs().ExisteAsync(default, default);
    }

    [Fact(DisplayName = "Sem rascunho, o processo publicado de mesmo identificador é o dono")]
    public async Task SemRascunho_ProcessoPublicadoEODono()
    {
        _cenario.ComProcessoPublicadoComoDono();

        (await Bloquear()).Should().BeTrue();
    }

    [Fact(DisplayName = "Sem rascunho nem processo não há dono")]
    public async Task SemRascunhoNemProcesso_NaoHaDono()
    {
        (await Bloquear()).Should().BeFalse();
        await _cenario.Rascunhos.Received(1).BloquearCompartilhadoAsync(_cenario.ProcessoId, Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "O bloqueio para confirmar pega o rascunho e depois o processo, em modo compartilhado")]
    public async Task BloquearCompartilhado_RascunhoDepoisProcesso()
    {
        _cenario.ComProcessoPublicadoComoDono();

        await Bloquear();

        Received.InOrder(() =>
        {
            _ = _cenario.Rascunhos.BloquearCompartilhadoAsync(_cenario.ProcessoId, Arg.Any<CancellationToken>());
            _ = _cenario.Processos.TravarParaLeituraAsync(_cenario.ProcessoId, Arg.Any<CancellationToken>());
        });
    }

    [Fact(DisplayName = "O bloqueio para escrita pega o rascunho e depois o processo, nessa ordem")]
    public async Task BloquearExclusivo_RascunhoDepoisProcesso()
    {
        await _cenario.Bloqueio.BloquearExclusivoAsync(_cenario.ProcessoId, CancellationToken.None);

        Received.InOrder(() =>
        {
            _ = _cenario.Rascunhos.ObterParaMutacaoAsync(_cenario.ProcessoId, Arg.Any<CancellationToken>());
            _ = _cenario.Processos.TravarAsync(_cenario.ProcessoId, Arg.Any<CancellationToken>());
        });
    }
}
