namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Npgsql;

using NSubstitute;
using NSubstitute.ExceptionExtensions;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Application.Commands.ReferenciasReservaDemografica;
using Unifesspa.UniPlus.Configuracao.Application.Persistence;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;

public sealed class CriarReferenciaReservaDemograficaCommandHandlerTests
{
    private readonly IReferenciaReservaDemograficaRepository _repository =
        Substitute.For<IReferenciaReservaDemograficaRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();

    private static CriarReferenciaReservaDemograficaCommand ComandoValido() =>
        new("2022", 78.50m, 1.20m, 8.40m, "Lei 12.711/2012, art. 10, III");

    [Fact(DisplayName = "Cria a referência, persiste e retorna o Id")]
    public async Task Handle_CensoLivre_CriaEPersiste()
    {
        _repository.CensoExisteEntreLivosAsync("2022", null, Arg.Any<CancellationToken>())
            .Returns(false);

        Result<Guid> resultado = await CriarReferenciaReservaDemograficaCommandHandler.Handle(
            ComandoValido(), _repository, _unitOfWork, CancellationToken.None);

        resultado.IsSuccess.Should().BeTrue();
        resultado.Value.Should().NotBe(Guid.Empty);
        await _repository.Received(1).AdicionarAsync(Arg.Any<ReferenciaReservaDemografica>(), Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Censo já existente entre vivos retorna conflito (CensoJaExiste)")]
    public async Task Handle_CensoDuplicado_RetornaConflito()
    {
        _repository.CensoExisteEntreLivosAsync("2022", null, Arg.Any<CancellationToken>())
            .Returns(true);

        Result<Guid> resultado = await CriarReferenciaReservaDemograficaCommandHandler.Handle(
            ComandoValido(), _repository, _unitOfWork, CancellationToken.None);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be(ReferenciaReservaDemograficaErrorCodes.CensoJaExiste);
        await _repository.DidNotReceive().AdicionarAsync(Arg.Any<ReferenciaReservaDemografica>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_CensoDuplicado_ApontaCampo()
    {
        _repository.CensoExisteEntreLivosAsync("2022", null, Arg.Any<CancellationToken>())
            .Returns(true);

        Result<Guid> resultado = await CriarReferenciaReservaDemograficaCommandHandler.Handle(
            ComandoValido(), _repository, _unitOfWork, CancellationToken.None);

        resultado.IsFailure.Should().BeTrue();
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(("censoReferencia", ReferenciaReservaDemograficaErrorCodes.CensoJaExiste));
        await _repository.DidNotReceive().AdicionarAsync(Arg.Any<ReferenciaReservaDemografica>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_CorridaNoCenso_RetornaCampo()
    {
        var erro = new PostgresException("violação sintética", "ERROR", "ERROR", PostgresErrorCodes.UniqueViolation,
            constraintName: RestricoesDoBanco.ReferenciaDemograficaCensoAtivos);
        _unitOfWork.SalvarAlteracoesAsync(Arg.Any<CancellationToken>()).ThrowsAsync(new DbUpdateException("erro", erro));
        Result<Guid> resultado = await CriarReferenciaReservaDemograficaCommandHandler.Handle(ComandoValido(), _repository, _unitOfWork, CancellationToken.None);
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(("censoReferencia", ReferenciaReservaDemograficaErrorCodes.CensoJaExiste));
        _unitOfWork.Received(1).DescartarAlteracoesNaoSalvas();
    }

    [Fact(DisplayName = "Percentual inválido propaga o erro de domínio sem persistir")]
    public async Task Handle_PercentualInvalido_RetornaErroSemPersistir()
    {
        _repository.CensoExisteEntreLivosAsync(Arg.Any<string>(), null, Arg.Any<CancellationToken>())
            .Returns(false);

        CriarReferenciaReservaDemograficaCommand comando = ComandoValido() with { PcdPercentual = 120m };

        Result<Guid> resultado = await CriarReferenciaReservaDemograficaCommandHandler.Handle(
            comando, _repository, _unitOfWork, CancellationToken.None);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be(ReferenciaReservaDemograficaErrorCodes.PercentualForaDeFaixa);
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_PercentualInvalidoECensoRepetido_AcumulaRecusas()
    {
        _repository.CensoExisteEntreLivosAsync("2022", null, Arg.Any<CancellationToken>()).Returns(true);
        Result<Guid> resultado = await CriarReferenciaReservaDemograficaCommandHandler.Handle(
            ComandoValido() with { PcdPercentual = 120m }, _repository, _unitOfWork, CancellationToken.None);
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("pcdPercentual", ReferenciaReservaDemograficaErrorCodes.PercentualForaDeFaixa),
            ("censoReferencia", ReferenciaReservaDemograficaErrorCodes.CensoJaExiste));
        await _repository.DidNotReceive().AdicionarAsync(Arg.Any<ReferenciaReservaDemografica>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_CensoRecusado_NaoConsultaUnicidade()
    {
        Result<Guid> resultado = await CriarReferenciaReservaDemograficaCommandHandler.Handle(
            ComandoValido() with { CensoReferencia = " " }, _repository, _unitOfWork, CancellationToken.None);
        resultado.Errors.Should().ContainSingle(e => e.Field == "censoReferencia" && e.Error.Code == ReferenciaReservaDemograficaErrorCodes.CensoObrigatorio);
        await _repository.DidNotReceive().CensoExisteEntreLivosAsync(Arg.Any<string>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>());
    }

    [Theory(DisplayName = "Percentual ausente é recusado como obrigatório sem gravação")]
    [InlineData("ppiPercentual")]
    [InlineData("quilombolaPercentual")]
    [InlineData("pcdPercentual")]
    public async Task Handle_PercentualAusente_RecusaComoObrigatorioSemGravar(string campo)
    {
        CriarReferenciaReservaDemograficaCommand comando = campo switch
        {
            "ppiPercentual" => ComandoValido() with { PpiPercentual = null },
            "quilombolaPercentual" => ComandoValido() with { QuilombolaPercentual = null },
            _ => ComandoValido() with { PcdPercentual = null },
        };

        Result<Guid> resultado = await CriarReferenciaReservaDemograficaCommandHandler.Handle(
            comando, _repository, _unitOfWork, CancellationToken.None);

        resultado.Errors.Should().ContainSingle(e => e.Field == campo && e.Error.Code == CodigosDeValidacao.Obrigatorio);
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Percentuais zero são aceitos e gravados: zero é resposta, ausente é que falta")]
    public async Task Handle_PercentuaisZero_CriaEPersiste()
    {
        _repository.CensoExisteEntreLivosAsync("2022", null, Arg.Any<CancellationToken>()).Returns(false);

        Result<Guid> resultado = await CriarReferenciaReservaDemograficaCommandHandler.Handle(
            ComandoValido() with { PpiPercentual = 0m, QuilombolaPercentual = 0m, PcdPercentual = 0m },
            _repository,
            _unitOfWork,
            CancellationToken.None);

        resultado.IsSuccess.Should().BeTrue();
        await _unitOfWork.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }
}
