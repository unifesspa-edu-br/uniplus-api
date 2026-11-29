namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Application.Commands.TiposFase;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;

public sealed class RemoverTipoFaseCommandHandlerTests
{
    private readonly ITipoFaseRepository _repository = Substitute.For<ITipoFaseRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();

    private static TipoFase Fase() =>
        TipoFase.Criar(
            "INSCRICAO", "Inscrição", null, null, "NO_EDITAL",
            new SinalizadoresInformados(AgrupaEtapas: false, PermitePedidoDeReenvio: false, ColetaInscricao: false, ColetaSolicitacaoIsencao: false, OrganizadaEmChamadas: false)).Value!;

    [Fact(DisplayName = "Fase existente faz soft-delete (Remover + Salvar), nunca bloqueada")]
    public async Task Handle_Existente_FazSoftDelete()
    {
        TipoFase fase = Fase();
        _repository.ObterPorIdAsync(fase.Id, Arg.Any<CancellationToken>()).Returns(fase);

        Result resultado = await RemoverTipoFaseCommandHandler.Handle(
            new RemoverTipoFaseCommand(fase.Id), _repository, _unitOfWork, CancellationToken.None);

        resultado.IsSuccess.Should().BeTrue();
        _repository.Received(1).Remover(fase);
        await _unitOfWork.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Tipo de fase inexistente retorna NaoEncontrado (404)")]
    public async Task Handle_Inexistente_RetornaNaoEncontrado()
    {
        Guid id = Guid.CreateVersion7();
        _repository.ObterPorIdAsync(id, Arg.Any<CancellationToken>()).Returns((TipoFase?)null);

        Result resultado = await RemoverTipoFaseCommandHandler.Handle(
            new RemoverTipoFaseCommand(id), _repository, _unitOfWork, CancellationToken.None);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be(TipoFaseErrorCodes.NaoEncontrado);
        _repository.DidNotReceive().Remover(Arg.Any<TipoFase>());
    }
}
