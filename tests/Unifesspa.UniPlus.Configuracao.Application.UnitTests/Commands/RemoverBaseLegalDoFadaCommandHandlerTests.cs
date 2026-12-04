namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Application.Commands.BaseLegalDoFada;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Contracts;

public sealed class RemoverBaseLegalDoFadaCommandHandlerTests
{
    private readonly IBaseLegalDoFadaRepository _repository = Substitute.For<IBaseLegalDoFadaRepository>();
    private readonly IProcessosQueCitamCadastroReader _reader = Substitute.For<IProcessosQueCitamCadastroReader>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();

    private static BaseLegalDoFada Existente() =>
        BaseLegalDoFada.Criar(
            "PORTARIA",
            "Portaria Unifesspa nº 2514/2023",
            "Institui inclusão regional",
            [("1504208", "Marabá", "PA")]).Value!;

    [Fact(DisplayName = "Registro existente faz soft-delete (Remover + Salvar) sem bloqueio")]
    public async Task Handle_Existente_FazSoftDelete()
    {
        BaseLegalDoFada existente = Existente();
        _repository.ObterPorIdAsync(existente.Id, Arg.Any<CancellationToken>()).Returns(existente);

        _reader.ListarAsync(CadastroCitadoPorProcesso.BaseLegalDoFada, existente.Id, 5, Arg.Any<CancellationToken>()).Returns(new ProcessosQueCitamCadastro([], 0, 0));
        Result resultado = await RemoverBaseLegalDoFadaCommandHandler.Handle(
            new RemoverBaseLegalDoFadaCommand(existente.Id), _repository, _reader, _unitOfWork, CancellationToken.None);

        resultado.IsSuccess.Should().BeTrue();
        _repository.Received(1).Remover(existente);
        await _unitOfWork.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Registro inexistente retorna NaoEncontrado sem remover")]
    public async Task Handle_Inexistente_RetornaNaoEncontrado()
    {
        Guid id = Guid.CreateVersion7();
        _repository.ObterPorIdAsync(id, Arg.Any<CancellationToken>()).Returns((BaseLegalDoFada?)null);

        Result resultado = await RemoverBaseLegalDoFadaCommandHandler.Handle(
            new RemoverBaseLegalDoFadaCommand(id), _repository, _reader, _unitOfWork, CancellationToken.None);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be(BaseLegalDoFadaErrorCodes.NaoEncontrado);
        await _reader.DidNotReceive().ListarAsync(Arg.Any<CadastroCitadoPorProcesso>(), Arg.Any<Guid>(), Arg.Any<int>(), Arg.Any<CancellationToken>());
        _repository.DidNotReceive().Remover(Arg.Any<BaseLegalDoFada>());
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }
    [Theory]
    [InlineData(1, 0, "1 processo seletivo: ps-a.")]
    [InlineData(1, 1, "2 processos seletivos: ps-a e mais 1 não publicado.")]
    [InlineData(0, 1, "1 processo seletivo não publicado.")]
    public async Task Handle_Citada_RecusaSemRemover(int publicados, int naoPublicados, string relacao)
    {
        BaseLegalDoFada existente = Existente();
        _repository.ObterPorIdAsync(existente.Id, Arg.Any<CancellationToken>()).Returns(existente);
        _reader.ListarAsync(CadastroCitadoPorProcesso.BaseLegalDoFada, existente.Id, 5, Arg.Any<CancellationToken>())
            .Returns(new ProcessosQueCitamCadastro(publicados == 0 ? [] : ["ps-a"], publicados, naoPublicados));
        Result resultado = await RemoverBaseLegalDoFadaCommandHandler.Handle(new(existente.Id), _repository, _reader, _unitOfWork, CancellationToken.None);
        resultado.Error!.Code.Should().Be(BaseLegalDoFadaErrorCodes.RemocaoBloqueadaPorProcessoSeletivo);
        resultado.Error.Message.Should().Be($"A base legal do FADA {existente.Codigo} não pode ser excluída porque é citada por {relacao}");
        _repository.DidNotReceive().Remover(Arg.Any<BaseLegalDoFada>());
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }
}
