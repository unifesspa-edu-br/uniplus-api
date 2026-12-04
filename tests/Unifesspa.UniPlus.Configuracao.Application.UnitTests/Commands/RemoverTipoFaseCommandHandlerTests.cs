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
using Unifesspa.UniPlus.Selecao.Contracts;

public sealed class RemoverTipoFaseCommandHandlerTests
{
    private readonly ITipoFaseRepository _repository = Substitute.For<ITipoFaseRepository>();
    private readonly IProcessosQueCitamCadastroReader _reader = Substitute.For<IProcessosQueCitamCadastroReader>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();

    private static TipoFase Fase() =>
        TipoFase.Criar(
            "INSCRICAO", "Inscrição", null, null, "NO_EDITAL",
            new SinalizadoresInformados(AgrupaEtapas: false, PermitePedidoDeReenvio: false, ColetaInscricao: false, ColetaSolicitacaoIsencao: false, OrganizadaEmChamadas: false)).Value!;

    [Fact(DisplayName = "Fase sem citação é removida")]
    public async Task Handle_Existente_FazSoftDelete()
    {
        TipoFase fase = Fase();
        _repository.ObterPorIdAsync(fase.Id, Arg.Any<CancellationToken>()).Returns(fase);

        _reader.ListarAsync(CadastroCitadoPorProcesso.TipoDeFase, fase.Id, 5, Arg.Any<CancellationToken>()).Returns(new ProcessosQueCitamCadastro([], 0, 0));
        Result resultado = await RemoverTipoFaseCommandHandler.Handle(
            new RemoverTipoFaseCommand(fase.Id), _repository, _reader, _unitOfWork, CancellationToken.None);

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
            new RemoverTipoFaseCommand(id), _repository, _reader, _unitOfWork, CancellationToken.None);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be(TipoFaseErrorCodes.NaoEncontrado);
        _repository.DidNotReceive().Remover(Arg.Any<TipoFase>());
        await _reader.DidNotReceive().ListarAsync(Arg.Any<CadastroCitadoPorProcesso>(), Arg.Any<Guid>(), Arg.Any<int>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(1, 0, "1 processo seletivo: ps-a.")]
    [InlineData(1, 1, "2 processos seletivos: ps-a e mais 1 não publicado.")]
    [InlineData(0, 1, "1 processo seletivo não publicado.")]
    public async Task Handle_Citado_RecusaSemRemover(int publicados, int naoPublicados, string relacao)
    {
        TipoFase fase = Fase();
        _repository.ObterPorIdAsync(fase.Id, Arg.Any<CancellationToken>()).Returns(fase);
        _reader.ListarAsync(CadastroCitadoPorProcesso.TipoDeFase, fase.Id, 5, Arg.Any<CancellationToken>())
            .Returns(new ProcessosQueCitamCadastro(publicados > 0 ? ["ps-a"] : [], publicados, naoPublicados));
        Result resultado = await RemoverTipoFaseCommandHandler.Handle(new(fase.Id), _repository, _reader, _unitOfWork, CancellationToken.None);
        resultado.Error!.Code.Should().Be(TipoFaseErrorCodes.RemocaoBloqueadaPorProcessoSeletivo);
        resultado.Error.Message.Should().Be($"O tipo de fase INSCRICAO não pode ser excluído porque é citado por {relacao}");
        _repository.DidNotReceive().Remover(Arg.Any<TipoFase>());
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }
}
