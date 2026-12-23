namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.PareceresDaClassificacao;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Npgsql;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.PareceresDaClassificacao;
using Unifesspa.UniPlus.Selecao.Application.DTOs.PareceresDaClassificacao;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.PareceresDaClassificacao;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

public sealed class EmitirPareceresDaClassificacaoCommandHandlerTests
{
    private readonly IComposicaoDaBancaRepository _composicoes = Substitute.For<IComposicaoDaBancaRepository>();
    private readonly IUnitOfWork _unidade = Substitute.For<IUnitOfWork>();
    private readonly TimeProvider _relogio = Substitute.For<TimeProvider>();

    public EmitirPareceresDaClassificacaoCommandHandlerTests() => _relogio.GetUtcNow().Returns(CenarioDoParecerDaClassificacao.Instante);

    [Fact(DisplayName = "O processo é travado antes da banca, e o instante só é lido depois das duas travas")]
    public async Task Handle_PedidoAceito_TravaNaOrdemESalva()
    {
        CenarioDoParecerDaClassificacao c = await CenarioDoParecerDaClassificacao.CriarAsync();

        Result<ReciboDosPareceresDto> resultado = await ExecutarAsync(c, c.Comando([0]));

        resultado.IsSuccess.Should().BeTrue();
        Received.InOrder(() =>
        {
            _ = c.Processos.TravarSemImpedirLinhasFilhasAsync(c.ProcessoId, Arg.Any<CancellationToken>());
            _ = _composicoes.TravarParaDecidirAsync(c.ProcessoId, c.Ato.Vinculos.BancaId, Arg.Any<CancellationToken>());
            _relogio.GetUtcNow();
            c.Pareceres.Adicionar(Arg.Any<ParecerDaClassificacao>());
            _ = _unidade.SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
        });
    }

    [Fact(DisplayName = "O pedido recusado não salva nada")]
    public async Task Handle_PedidoRecusado_NaoSalva()
    {
        CenarioDoParecerDaClassificacao c = await CenarioDoParecerDaClassificacao.CriarAsync();

        (await ExecutarAsync(c, c.Comando([0], Guid.NewGuid()))).IsFailure.Should().BeTrue();

        await _unidade.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
    }

    [Theory(DisplayName = "O conflito ao salvar vira recusa, sem deixar os pareceres por salvar na resposta que a chave de idempotência guarda")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Handle_ConflitoAoSalvar_DescartaERecusa(bool indiceUnico)
    {
        CenarioDoParecerDaClassificacao c = await CenarioDoParecerDaClassificacao.CriarAsync();
        _unidade.SalvarAlteracoesAsync(Arg.Any<CancellationToken>()).Returns<Task<int>>(_ => throw Conflito(indiceUnico));

        Result<ReciboDosPareceresDto> resultado = await ExecutarAsync(c, c.Comando([0]));

        resultado.Error!.Code.Should().Be("uniplus.concorrencia.conflito");
        _unidade.Received(1).DescartarAlteracoesNaoSalvas();
    }

    private static Exception Conflito(bool indiceUnico) => indiceUnico
        ? new DbUpdateException("erro",
            new PostgresException("erro", "ERROR", "ERROR", "23505", constraintName: "ux_pareceres_da_classificacao_primeiro"))
        : new DbUpdateConcurrencyException();

    private Task<Result<ReciboDosPareceresDto>> ExecutarAsync(CenarioDoParecerDaClassificacao c, EmitirPareceresDaClassificacaoCommand comando) =>
        EmitirPareceresDaClassificacaoCommandHandler.Handle(comando, c.Emissao(), c.Processos, _composicoes, _unidade, _relogio, CancellationToken.None);
}
