namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Commands.TurmasDeIngresso;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Application.Commands.TurmasDeIngresso;
using Unifesspa.UniPlus.Configuracao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;

public sealed class ExcluirTurmaDeIngressoCommandHandlerTests
{
    private readonly IOfertaCursoRepository _repository = Substitute.For<IOfertaCursoRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();

    private Task<Result> Excluir(Guid ofertaId, Guid turmaId) =>
        ExcluirTurmaDeIngressoCommandHandler.Handle(
            new ExcluirTurmaDeIngressoCommand(ofertaId, turmaId), _repository, _unitOfWork, CancellationToken.None);

    [Fact(DisplayName = "Excluir tira a turma da oferta, manda o repositório removê-la e grava uma vez")]
    public async Task Handle_TurmaExistente_RemoveEGrava()
    {
        OfertaCurso oferta = OfertaComTurmasDeTeste.Oferta();
        TurmaDeIngresso turma = OfertaComTurmasDeTeste.Cadastrada(oferta, OfertaComTurmasDeTeste.Dados());
        _repository.ObterComTurmasParaAlterarAsync(oferta.Id, Arg.Any<CancellationToken>()).Returns(oferta);

        Result resultado = await Excluir(oferta.Id, turma.Id);

        resultado.IsSuccess.Should().BeTrue();
        oferta.TurmasDeIngresso.Should().BeEmpty();
        _repository.Received(1).RemoverTurmaDeIngresso(turma);
        await _unitOfWork.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Turma que não é da oferta: não encontrada, sem remover nem gravar")]
    public async Task Handle_TurmaDeOutraOferta_NaoEncontrada()
    {
        OfertaCurso oferta = OfertaComTurmasDeTeste.Oferta();
        _repository.ObterComTurmasParaAlterarAsync(oferta.Id, Arg.Any<CancellationToken>()).Returns(oferta);

        Result resultado = await Excluir(oferta.Id, Guid.CreateVersion7());

        resultado.Error!.Code.Should().Be(TurmaDeIngressoErrorCodes.NaoEncontrada);
        _repository.DidNotReceive().RemoverTurmaDeIngresso(Arg.Any<TurmaDeIngresso>());
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Oferta inexistente ou excluída: oferta não encontrada")]
    public async Task Handle_OfertaInexistente_OfertaNaoEncontrada()
    {
        _repository.ObterComTurmasParaAlterarAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns((OfertaCurso?)null);

        Result resultado = await Excluir(Guid.CreateVersion7(), Guid.CreateVersion7());

        resultado.Error!.Code.Should().Be(OfertaCursoErrorCodes.NaoEncontrada);
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }
}
