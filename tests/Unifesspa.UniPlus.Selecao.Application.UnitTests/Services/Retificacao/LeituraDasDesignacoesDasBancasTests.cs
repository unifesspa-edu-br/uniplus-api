namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Retificacao;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Selecao.Application.Services.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class LeituraDasDesignacoesDasBancasTests
{
    private readonly ServicosDoCongelamentoDeTeste _servicos = new();
    private static readonly DateTimeOffset Instante = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task LerAsync_SemBancasRetiradas_NaoConsultaComposicao()
    {
        await LerAsync([]);
        await _servicos.ComposicaoDasBancas.DidNotReceiveWithAnyArgs().ResumirAsync(default!, default, default);
    }

    [Fact]
    public async Task LerAsync_ComBancasRetiradas_IdentificaAsDesignacoesNoMesmoInstante()
    {
        Guid registrada = Guid.NewGuid();
        Guid montagem = Guid.NewGuid();
        _servicos.ComposicaoDasBancas.ResumirAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Instante, Arg.Any<CancellationToken>())
            .Returns(new Dictionary<Guid, ResumoDaComposicaoDaBanca> { [registrada] = new(true, false, 0, 0), [montagem] = new(false, true, 0, 0) });
        DadosDaExecucao dados = await LerAsync([registrada, montagem]);
        dados.BancasComDesignacaoRegistrada.Should().BeEquivalentTo([registrada]);
        dados.BancasComDesignacaoEmMontagem.Should().BeEquivalentTo([montagem]);
        await _servicos.ComposicaoDasBancas.Received(1).ResumirAsync(Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Contains(registrada) && ids.Contains(montagem)), Instante, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task LerAsync_FonteIndisponivel_PropagaAFalha()
    {
        _servicos.ComposicaoDasBancas.ResumirAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Instante, Arg.Any<CancellationToken>())
            .Returns<Task<IReadOnlyDictionary<Guid, ResumoDaComposicaoDaBanca>>>(_ => throw new InvalidOperationException("fonte indisponível"));
        Func<Task> leitura = async () => await LerAsync([Guid.NewGuid()]);
        await leitura.Should().ThrowAsync<InvalidOperationException>().WithMessage("fonte indisponível");
    }

    private Task<DadosDaExecucao> LerAsync(IReadOnlyCollection<Guid> bancas)
    {
        ProcessoSeletivo processo = ProcessoSeletivoConformeBuilder.Criar("Processo de seleção", out _);
        return _servicos.DadosDaExecucao().LerAsync(processo.Id, ConfiguracaoPublicadaDeTeste.DoProcesso(processo), Instante, bancas, CancellationToken.None);
    }
}
