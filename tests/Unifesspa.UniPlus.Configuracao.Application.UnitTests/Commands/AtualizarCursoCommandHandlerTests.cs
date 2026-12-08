namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Application.Commands.Cursos;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;

public sealed class AtualizarCursoCommandHandlerTests
{
    private readonly ICursoRepository _repository = Substitute.For<ICursoRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();

    private static Curso CursoExistente(string codigo = "ENG_CIVIL") =>
        Curso.Criar(codigo, "Engenharia Civil", "Bacharelado", "Graduação", null).Value!;

    private static AtualizarCursoCommand Comando(Guid id, string codigo = "ENG_CIVIL") =>
        new(id, codigo, "Engenharia Civil", "Bacharelado", "Graduação", null);

    [Fact(DisplayName = "Curso inexistente retorna NaoEncontrado (404)")]
    public async Task Handle_Inexistente_RetornaNaoEncontrado()
    {
        Guid id = Guid.CreateVersion7();
        _repository.ObterPorIdAsync(id, Arg.Any<CancellationToken>()).Returns((Curso?)null);

        Result resultado = await AtualizarCursoCommandHandler.Handle(
            Comando(id), _repository, _unitOfWork, CancellationToken.None);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be(CursoErrorCodes.NaoEncontrado);
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Editar para um código que colide com outro curso vivo retorna conflito (409)")]
    public async Task Handle_CodigoColidente_RetornaConflito()
    {
        Curso existente = CursoExistente("ENG_CIVIL");
        _repository.ObterPorIdAsync(existente.Id, Arg.Any<CancellationToken>()).Returns(existente);
        // O novo código "MEDICINA" já pertence a outro curso vivo.
        _repository.CodigoExisteEntreVivosAsync("MEDICINA", existente.Id, Arg.Any<CancellationToken>()).Returns(true);

        Result resultado = await AtualizarCursoCommandHandler.Handle(
            Comando(existente.Id, codigo: "MEDICINA"), _repository, _unitOfWork, CancellationToken.None);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be(CursoErrorCodes.CodigoJaExiste);
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Editar para um código distinto e livre é aceito e persiste")]
    public async Task Handle_CodigoDistintoLivre_Aceita()
    {
        Curso existente = CursoExistente("ENG_CIVIL");
        _repository.ObterPorIdAsync(existente.Id, Arg.Any<CancellationToken>()).Returns(existente);
        _repository.CodigoExisteEntreVivosAsync("ENG_CIVIL_NOVO", existente.Id, Arg.Any<CancellationToken>()).Returns(false);

        Result resultado = await AtualizarCursoCommandHandler.Handle(
            Comando(existente.Id, codigo: "ENG_CIVIL_NOVO"), _repository, _unitOfWork, CancellationToken.None);

        resultado.IsSuccess.Should().BeTrue();
        existente.Codigo.Should().Be("ENG_CIVIL_NOVO");
        await _unitOfWork.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Editar sem mudar o código não consulta a unicidade")]
    public async Task Handle_CodigoInalterado_NaoChecaUnicidade()
    {
        Curso existente = CursoExistente("ENG_CIVIL");
        _repository.ObterPorIdAsync(existente.Id, Arg.Any<CancellationToken>()).Returns(existente);

        Result resultado = await AtualizarCursoCommandHandler.Handle(
            Comando(existente.Id, codigo: "ENG_CIVIL"), _repository, _unitOfWork, CancellationToken.None);

        resultado.IsSuccess.Should().BeTrue();
        await _repository.DidNotReceive()
            .CodigoExisteEntreVivosAsync(Arg.Any<string>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Grupo de área do ENEM inválido propaga o erro de domínio e inexistência sem persistir")]
    public async Task Handle_GrupoAreaEnemInvalido_RetornaRecusasEAviso()
    {
        Result resultado = await AtualizarCursoCommandHandler.Handle(
            Comando(Guid.CreateVersion7()) with { GrupoAreaEnem = "Exatas" }, _repository, _unitOfWork, CancellationToken.None);

        resultado.IsFailure.Should().BeTrue();
        resultado.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            ("grupoAreaEnem", CursoErrorCodes.GrupoAreaEnemInvalido), (null, CursoErrorCodes.NaoEncontrado));
        await _repository.Received(1).ObterPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Pedido inválido e cadastro inexistente retornam todas as recusas")]
    public async Task Handle_PayloadInvalidoEIdInexistente_RetornaViolacaoDeValidacao()
    {
        Guid id = Guid.CreateVersion7();
        var comando = new AtualizarCursoCommand(id, "", "", "", "", null);

        Result resultado = await AtualizarCursoCommandHandler.Handle(
            comando, _repository, _unitOfWork, CancellationToken.None);

        resultado.IsFailure.Should().BeTrue();
        resultado.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            ("codigo", CursoErrorCodes.CodigoObrigatorio), ("nome", CursoErrorCodes.NomeObrigatorio),
            ("grau", CursoErrorCodes.GrauObrigatorio), ("nivelEnsino", CursoErrorCodes.NivelEnsinoObrigatorio),
            (null, CursoErrorCodes.NaoEncontrado));
        await _repository.Received(1).ObterPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }
    [Fact]
    public async Task Handle_NomeInvalidoECodigoRepetido_ReuneRecusas()
    {
        Curso curso = CursoExistente();
        _repository.ObterPorIdAsync(curso.Id, Arg.Any<CancellationToken>()).Returns(curso);
        _repository.CodigoExisteEntreVivosAsync("MEDICINA", curso.Id, Arg.Any<CancellationToken>()).Returns(true);
        Result resultado = await AtualizarCursoCommandHandler.Handle(
            Comando(curso.Id, "MEDICINA") with { Nome = "" }, _repository, _unitOfWork, CancellationToken.None);
        resultado.Errors.Select(erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("nome", CursoErrorCodes.NomeObrigatorio), ("codigo", CursoErrorCodes.CodigoJaExiste));
        curso.Codigo.Should().Be("ENG_CIVIL");
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }
}
