namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Application.Commands.CalendariosDiasUteis;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;

public sealed class CoberturaNoComandoDeCriacaoTests
{
    private readonly ICalendarioDiasUteisRepository _repository = Substitute.For<ICalendarioDiasUteisRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();

    [Fact]
    public async Task Handle_CoberturaInformada_RepassaAoAgregado()
    {
        var inicio = new DateOnly(2027, 1, 1);
        var fim = new DateOnly(2027, 12, 31);
        var comando = new CriarCalendarioDiasUteisCommand("2027", inicio, fim,
            [new DiaNaoUtilCommandItem("NACIONAL", inicio, "Ano novo", null, null, null)]);
        Result<Guid> resultado = await CriarCalendarioDiasUteisCommandHandler.Handle(comando, _repository, _unitOfWork, CancellationToken.None);
        resultado.IsSuccess.Should().BeTrue();
        await _repository.Received(1).AdicionarAsync(Arg.Is<CalendarioDiasUteis>(c =>
            c.Cobertura != null && c.Cobertura.Inicio == inicio && c.Cobertura.Fim == fim), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_CoberturaAusente_RetornaErrosDosDoisCampos()
    {
        var comando = new CriarCalendarioDiasUteisCommand("2027", null, null,
            [new DiaNaoUtilCommandItem("NACIONAL", new DateOnly(2027, 1, 1), "Ano novo", null, null, null)]);
        Result<Guid> resultado = await CriarCalendarioDiasUteisCommandHandler.Handle(comando, _repository, _unitOfWork, CancellationToken.None);
        resultado.IsFailure.Should().BeTrue();
        resultado.Errors.Select(e => e.Field).Should().BeEquivalentTo("inicioDaCobertura", "fimDaCobertura");
    }
}
