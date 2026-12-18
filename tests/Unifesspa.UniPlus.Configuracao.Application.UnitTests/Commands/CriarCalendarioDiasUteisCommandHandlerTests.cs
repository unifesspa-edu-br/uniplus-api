namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Application.Commands.CalendariosDiasUteis;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;

public sealed class CriarCalendarioDiasUteisCommandHandlerTests
{
    private readonly ICalendarioDiasUteisRepository _repository = Substitute.For<ICalendarioDiasUteisRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();

    private static CriarCalendarioDiasUteisCommand ComandoValido() =>
        new(
            "2027.1",
            new DateOnly(2027, 1, 1),
            new DateOnly(2027, 12, 31),
            [new DiaNaoUtilCommandItem(
                "MUNICIPAL",
                new DateOnly(2027, 5, 8),
                "Aniversário de Marabá",
                "1504208",
                "Marabá",
                "PA")]);

    [Fact(DisplayName = "Cria o calendário, persiste e retorna o Id")]
    public async Task Handle_ComandoValido_CriaEPersiste()
    {
        Result<Guid> resultado = await CriarCalendarioDiasUteisCommandHandler.Handle(
            ComandoValido(), _repository, _unitOfWork, CancellationToken.None);

        resultado.IsSuccess.Should().BeTrue();
        resultado.Value.Should().NotBe(Guid.Empty);
        await _repository.Received(1).AdicionarAsync(
            Arg.Is<CalendarioDiasUteis>(c => c.DiasNaoUteis.Single().MunicipioIbge == "1504208"
                && c.DiasNaoUteis.Single().MunicipioNome == "Marabá"
                && c.DiasNaoUteis.Single().MunicipioUf == "PA"),
            Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Comando com versão do calendário vazia falha sem persistir")]
    public async Task Handle_VersaoDoCalendarioVazia_RetornaErroSemPersistir()
    {
        CriarCalendarioDiasUteisCommand comando = ComandoValido() with { VersaoDoCalendario = string.Empty };

        Result<Guid> resultado = await CriarCalendarioDiasUteisCommandHandler.Handle(
            comando, _repository, _unitOfWork, CancellationToken.None);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be(CalendarioDiasUteisErrorCodes.VersaoDoCalendarioObrigatoria);
        await _repository.DidNotReceive().AdicionarAsync(Arg.Any<CalendarioDiasUteis>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Comando com versão e lista de dias nulas não lança — devolve violação de domínio sem persistir")]
    public async Task Handle_VersaoEListaNulas_NaoLancaEDevolveViolacaoDeDominio()
    {
        var comando = new CriarCalendarioDiasUteisCommand(null, new DateOnly(2027, 1, 1), new DateOnly(2027, 12, 31), null);

        Result<Guid> resultado = await CriarCalendarioDiasUteisCommandHandler.Handle(
            comando, _repository, _unitOfWork, CancellationToken.None);

        resultado.IsFailure.Should().BeTrue();
        resultado.Errors.Should().HaveCount(2);
        await _repository.DidNotReceive().AdicionarAsync(Arg.Any<CalendarioDiasUteis>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }
}
