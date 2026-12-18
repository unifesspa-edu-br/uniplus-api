namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using NSubstitute;
using NSubstitute.ExceptionExtensions;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Application.Commands.CalendariosDiasUteis;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;

public sealed class RemoverCalendarioDiasUteisCommandHandlerTests
{
    private readonly ICalendarioDiasUteisRepository _repository = Substitute.For<ICalendarioDiasUteisRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();

    private static CalendarioDiasUteis Novo() =>
        CalendarioDiasUteis.Criar(
            "2027.1",
            CoberturaDeTeste.Inicio,
            CoberturaDeTeste.Fim,
            [new DiaNaoUtilCriacao("NACIONAL", null, null, null, new DateOnly(2027, 1, 1), "Confraternização Universal")]).Value!;

    [Fact(DisplayName = "Id inexistente retorna NaoEncontrado")]
    public async Task Handle_NaoEncontrado_RetornaErro()
    {
        Guid id = Guid.NewGuid();
        _repository.ObterPorIdAsync(id, Arg.Any<CancellationToken>()).Returns((CalendarioDiasUteis?)null);

        Result resultado = await RemoverCalendarioDiasUteisCommandHandler.Handle(
            new RemoverCalendarioDiasUteisCommand(id), _repository, _unitOfWork, CancellationToken.None);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be(CalendarioDiasUteisErrorCodes.NaoEncontrado);
        _repository.DidNotReceive().Remover(Arg.Any<CalendarioDiasUteis>());
    }

    [Fact(DisplayName = "Calendário vigente não pode ser removido (NaoRemoveVigente)")]
    public async Task Handle_CalendarioVigente_RetornaErroSemRemover()
    {
        CalendarioDiasUteis calendario = Novo();
        calendario.MarcarVigente();
        _repository.ObterPorIdAsync(calendario.Id, Arg.Any<CancellationToken>()).Returns(calendario);

        Result resultado = await RemoverCalendarioDiasUteisCommandHandler.Handle(
            new RemoverCalendarioDiasUteisCommand(calendario.Id), _repository, _unitOfWork, CancellationToken.None);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be(CalendarioDiasUteisErrorCodes.NaoRemoveVigente);
        _repository.DidNotReceive().Remover(Arg.Any<CalendarioDiasUteis>());
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Calendário não vigente é removido e persistido")]
    public async Task Handle_CalendarioNaoVigente_RemoveEPersiste()
    {
        CalendarioDiasUteis calendario = Novo();
        _repository.ObterPorIdAsync(calendario.Id, Arg.Any<CancellationToken>()).Returns(calendario);

        Result resultado = await RemoverCalendarioDiasUteisCommandHandler.Handle(
            new RemoverCalendarioDiasUteisCommand(calendario.Id), _repository, _unitOfWork, CancellationToken.None);

        resultado.IsSuccess.Should().BeTrue();
        _repository.Received(1).Remover(calendario);
        await _unitOfWork.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Remoção colidindo com ativação concorrente do mesmo calendário (xmin) propaga sem catch local (ADR-0119)")]
    public async Task Handle_ConcorrenciaOtimista_PropagaSemCatchLocal()
    {
        CalendarioDiasUteis calendario = Novo();
        _repository.ObterPorIdAsync(calendario.Id, Arg.Any<CancellationToken>()).Returns(calendario);
        _unitOfWork.SalvarAlteracoesAsync(Arg.Any<CancellationToken>())
            .ThrowsAsync(new DbUpdateConcurrencyException("conflito sintético de teste"));

        Func<Task> act = async () => await RemoverCalendarioDiasUteisCommandHandler.Handle(
            new RemoverCalendarioDiasUteisCommand(calendario.Id), _repository, _unitOfWork, CancellationToken.None);

        await act.Should().ThrowAsync<DbUpdateConcurrencyException>(
            "o GlobalExceptionMiddleware mapeia a exceção para 409 centralmente (ADR-0119) — endpoint DELETE não é idempotency-protected");
    }
}
