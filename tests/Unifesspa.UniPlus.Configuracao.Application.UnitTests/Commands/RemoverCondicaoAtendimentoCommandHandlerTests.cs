namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Application.Commands.CondicoesAtendimento;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Contracts;

public sealed class RemoverCondicaoAtendimentoCommandHandlerTests
{
    private readonly ICondicaoAtendimentoRepository _repository = Substitute.For<ICondicaoAtendimentoRepository>();
    private readonly IProcessosQueCitamCadastroReader _reader = Substitute.For<IProcessosQueCitamCadastroReader>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();

    public RemoverCondicaoAtendimentoCommandHandlerTests() =>
        _reader.ListarAsync(Arg.Any<CadastroCitadoPorProcesso>(), Arg.Any<Guid>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(new ProcessosQueCitamCadastro([], 0, 0));

    private static CondicaoAtendimentoEspecializado Condicao(string codigo = "DISLEXIA") =>
        CondicaoAtendimentoEspecializado.Criar(codigo, "Dislexia", null).Value!;

    [Fact(DisplayName = "Remover uma condição não reservada faz soft-delete (Remover + Salvar)")]
    public async Task Handle_CondicaoExistente_FazSoftDelete()
    {
        CondicaoAtendimentoEspecializado condicao = Condicao();
        _repository.ObterPorIdAsync(condicao.Id, Arg.Any<CancellationToken>()).Returns(condicao);

        Result resultado = await RemoverCondicaoAtendimentoCommandHandler.Handle(
            new RemoverCondicaoAtendimentoCommand(condicao.Id), _repository, _reader, _unitOfWork, CancellationToken.None);

        resultado.IsSuccess.Should().BeTrue();
        _repository.Received(1).Remover(condicao);
        await _unitOfWork.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Remover o código reservado PCD é bloqueado (RemocaoBloqueadaCodigoProtegido) sem persistir")]
    public async Task Handle_Pcd_Bloqueia()
    {
        CondicaoAtendimentoEspecializado pcd = Condicao(CodigoCondicao.Pcd);
        _repository.ObterPorIdAsync(pcd.Id, Arg.Any<CancellationToken>()).Returns(pcd);

        Result resultado = await RemoverCondicaoAtendimentoCommandHandler.Handle(
            new RemoverCondicaoAtendimentoCommand(pcd.Id), _repository, _reader, _unitOfWork, CancellationToken.None);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be(CondicaoAtendimentoErrorCodes.RemocaoBloqueadaCodigoProtegido);
        _repository.DidNotReceive().Remover(Arg.Any<CondicaoAtendimentoEspecializado>());
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Remover uma condição inexistente retorna NaoEncontrada (404)")]
    public async Task Handle_Inexistente_RetornaNaoEncontrada()
    {
        Guid id = Guid.CreateVersion7();
        _repository.ObterPorIdAsync(id, Arg.Any<CancellationToken>()).Returns((CondicaoAtendimentoEspecializado?)null);

        Result resultado = await RemoverCondicaoAtendimentoCommandHandler.Handle(
            new RemoverCondicaoAtendimentoCommand(id), _repository, _reader, _unitOfWork, CancellationToken.None);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be(CondicaoAtendimentoErrorCodes.NaoEncontrada);
        _repository.DidNotReceive().Remover(Arg.Any<CondicaoAtendimentoEspecializado>());
        await _reader.DidNotReceive().ListarAsync(Arg.Any<CadastroCitadoPorProcesso>(), Arg.Any<Guid>(), Arg.Any<int>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_CitadaPorProcesso_RecusaSemRemover()
    {
        CondicaoAtendimentoEspecializado condicao = Condicao();
        _repository.ObterPorIdAsync(condicao.Id, Arg.Any<CancellationToken>()).Returns(condicao);
        _reader.ListarAsync(CadastroCitadoPorProcesso.CondicaoDeAtendimento, condicao.Id, 5, Arg.Any<CancellationToken>())
            .Returns(new ProcessosQueCitamCadastro(["ps-a"], 1, 1));
        Result resultado = await RemoverCondicaoAtendimentoCommandHandler.Handle(new(condicao.Id), _repository, _reader, _unitOfWork, CancellationToken.None);
        resultado.Error!.Code.Should().Be(CondicaoAtendimentoErrorCodes.RemocaoBloqueadaPorProcessoSeletivo);
        resultado.Error.Message.Should().Be("A condição de atendimento DISLEXIA não pode ser excluída porque é citada por 2 processos seletivos: ps-a e mais 1 não publicado.");
        _repository.DidNotReceive().Remover(Arg.Any<CondicaoAtendimentoEspecializado>());
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_PcdCitadaPorProcesso_AcumulaRecusasEmOrdem()
    {
        CondicaoAtendimentoEspecializado pcd = Condicao(CodigoCondicao.Pcd);
        _repository.ObterPorIdAsync(pcd.Id, Arg.Any<CancellationToken>()).Returns(pcd);
        _reader.ListarAsync(CadastroCitadoPorProcesso.CondicaoDeAtendimento, pcd.Id, 5, Arg.Any<CancellationToken>())
            .Returns(new ProcessosQueCitamCadastro(["ps-a"], 1, 0));
        Result resultado = await RemoverCondicaoAtendimentoCommandHandler.Handle(new(pcd.Id), _repository, _reader, _unitOfWork, CancellationToken.None);
        resultado.Errors.Select(e => (e.Error.Code, e.Error.Message)).Should().Equal(
            (CondicaoAtendimentoErrorCodes.RemocaoBloqueadaCodigoProtegido, "A condição reservada 'PCD' não pode ser removida."),
            (CondicaoAtendimentoErrorCodes.RemocaoBloqueadaPorProcessoSeletivo, "A condição de atendimento PCD não pode ser excluída porque é citada por 1 processo seletivo: ps-a."));
        _repository.DidNotReceive().Remover(Arg.Any<CondicaoAtendimentoEspecializado>());
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }
}
