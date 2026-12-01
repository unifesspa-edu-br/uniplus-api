namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

public sealed class LerSnapshotAtualDoProcessoTests
{
    [Fact]
    public async Task Handle_SemPermissaoDeConfigurar_IgnoraInstanteParaEscolherVersao()
    {
        Guid processoId = Guid.CreateVersion7();
        VersaoConfiguracao atual = DivulgacaoDeTeste.VersaoSemReferenciaTemporal(processoId);
        IProcessoSeletivoRepository processos = Substitute.For<IProcessoSeletivoRepository>();
        processos.ObterVersaoAtualAsync(processoId, Arg.Any<CancellationToken>()).Returns(atual);
        DateTimeOffset instante = new(2000, 1, 1, 0, 0, 0, TimeSpan.Zero);
        Result<SnapshotVigenteDto> resultado = await LerSnapshotVigenteQueryHandler.Handle(
            new(processoId, instante), processos, Substitute.For<IVerificadorDeAcesso>(), Substitute.For<TimeProvider>(), default);
        resultado.Value!.SnapshotPublicacaoId.Should().Be(atual.Id);
        await processos.DidNotReceiveWithAnyArgs().ObterVersaoVigenteAsync(default, default, default);
    }
}
