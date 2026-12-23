namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.ApontamentosDaClassificacao;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ApontamentosDaClassificacao;
using Unifesspa.UniPlus.Selecao.Application.DTOs.ApontamentosDaClassificacao;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.ApontamentosDaClassificacao;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.PareceresDaClassificacao;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

public sealed class ApontarErroNaClassificacaoCommandHandlerTests
{
    private readonly IComposicaoDaBancaRepository _composicoes = Substitute.For<IComposicaoDaBancaRepository>();
    private readonly IUnitOfWork _unidade = Substitute.For<IUnitOfWork>();
    private readonly TimeProvider _relogio = Substitute.For<TimeProvider>();

    public ApontarErroNaClassificacaoCommandHandlerTests() => _relogio.GetUtcNow().Returns(CenarioDoParecerDaClassificacao.Instante);

    [Fact(DisplayName = "O processo é travado antes da banca, e o instante só é lido depois das duas travas")]
    public async Task Handle_PedidoAceito_TravaNaOrdemESalva()
    {
        CenarioDoApontamento c = await CenarioDoApontamento.CriarAsync();

        Result<ReciboDoApontamentoDto> resultado = await ExecutarAsync(c, c.Comando());

        resultado.IsSuccess.Should().BeTrue();
        Received.InOrder(() =>
        {
            _ = c.Banca.Processos.TravarSemImpedirLinhasFilhasAsync(c.Banca.ProcessoId, Arg.Any<CancellationToken>());
            _ = _composicoes.TravarParaDecidirAsync(c.Banca.ProcessoId, c.Banca.Ato.Vinculos.BancaId, Arg.Any<CancellationToken>());
            _relogio.GetUtcNow();
            c.Apontamentos.Adicionar(Arg.Any<ErroApontadoNoCalculo>());
            _ = _unidade.SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
        });
    }

    [Fact(DisplayName = "O pedido recusado não salva nada")]
    public async Task Handle_PedidoRecusado_NaoSalva()
    {
        CenarioDoApontamento c = await CenarioDoApontamento.CriarAsync();

        (await ExecutarAsync(c, c.Comando(texto: ""))).IsFailure.Should().BeTrue();

        await _unidade.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
    }

    [Fact(DisplayName = "O conflito ao salvar vira recusa, sem deixar o apontamento por salvar na resposta que a chave de idempotência guarda")]
    public async Task Handle_ConflitoAoSalvar_DescartaERecusa()
    {
        CenarioDoApontamento c = await CenarioDoApontamento.CriarAsync();
        _unidade.SalvarAlteracoesAsync(Arg.Any<CancellationToken>()).Returns<Task<int>>(_ => throw new DbUpdateConcurrencyException());

        Result<ReciboDoApontamentoDto> resultado = await ExecutarAsync(c, c.Comando());

        resultado.Error!.Code.Should().Be("uniplus.concorrencia.conflito");
        _unidade.Received(1).DescartarAlteracoesNaoSalvas();
    }

    private Task<Result<ReciboDoApontamentoDto>> ExecutarAsync(CenarioDoApontamento c, ApontarErroNaClassificacaoCommand comando) =>
        ApontarErroNaClassificacaoCommandHandler.Handle(
            comando, c.Registro(), c.Banca.Processos, _composicoes, _unidade, _relogio, CancellationToken.None);
}
