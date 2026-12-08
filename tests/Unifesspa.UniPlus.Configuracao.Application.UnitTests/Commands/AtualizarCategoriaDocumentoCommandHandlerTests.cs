namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Npgsql;

using NSubstitute;
using NSubstitute.ExceptionExtensions;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Application.Commands.CategoriasDocumento;
using Unifesspa.UniPlus.Configuracao.Application.Persistence;
using Unifesspa.UniPlus.Configuracao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;

public sealed class AtualizarCategoriaDocumentoCommandHandlerTests
{
    private const string CodigoVivoConstraint = RestricoesDoBanco.CategoriaDeDocumentoCodigoAtivos;

    private readonly ICategoriaDocumentoRepository _repository = Substitute.For<ICategoriaDocumentoRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();

    private static CategoriaDocumento Existente(string codigo = "RENDA", int ordem = 10) =>
        CategoriaDocumento.Criar(codigo, "Renda", null, ordem).Value!;

    [Fact(DisplayName = "Atualização válida aplica os campos, inclusive a ordem, e persiste")]
    public async Task Handle_Valido_AtualizaEPersiste()
    {
        CategoriaDocumento categoria = Existente();
        _repository.ObterPorIdAsync(categoria.Id, Arg.Any<CancellationToken>()).Returns(categoria);

        Result resultado = await AtualizarCategoriaDocumentoCommandHandler.Handle(
            new AtualizarCategoriaDocumentoCommand(categoria.Id, "RENDA", "Renda familiar", "comprovação de renda", 45),
            _repository, _unitOfWork, CancellationToken.None);

        resultado.IsSuccess.Should().BeTrue();
        categoria.Nome.Should().Be("Renda familiar");
        categoria.Descricao.Should().Be("comprovação de renda");
        categoria.Ordem.Should().Be(45);
        await _unitOfWork.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Id inexistente retorna NaoEncontrada sem persistir")]
    public async Task Handle_Inexistente_RetornaNaoEncontrada()
    {
        _repository.ObterPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns((CategoriaDocumento?)null);

        Result resultado = await AtualizarCategoriaDocumentoCommandHandler.Handle(
            new AtualizarCategoriaDocumentoCommand(Guid.CreateVersion7(), "RENDA", "Renda", null, 0),
            _repository, _unitOfWork, CancellationToken.None);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be(CategoriaDocumentoErrorCodes.NaoEncontrada);
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Pedido inválido e registro inexistente retornam todas as recusas")]
    public async Task Handle_PayloadInvalido_RetornaRecusasEAviso()
    {
        Result resultado = await AtualizarCategoriaDocumentoCommandHandler.Handle(
            new AtualizarCategoriaDocumentoCommand(Guid.CreateVersion7(), "01", "", null, -1),
            _repository, _unitOfWork, CancellationToken.None);

        resultado.IsFailure.Should().BeTrue();
        resultado.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            ("codigo", CategoriaDocumentoErrorCodes.CodigoFormatoInvalido), ("nome", CategoriaDocumentoErrorCodes.NomeObrigatorio),
            ("ordem", CategoriaDocumentoErrorCodes.OrdemInvalida), (null, CategoriaDocumentoErrorCodes.NaoEncontrada));
        await _repository.Received(1).ObterPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Novo código já usado por outra categoria viva retorna CodigoJaExiste")]
    public async Task Handle_NovoCodigoOcupado_RetornaConflito()
    {
        CategoriaDocumento categoria = Existente();
        _repository.ObterPorIdAsync(categoria.Id, Arg.Any<CancellationToken>()).Returns(categoria);
        _repository.CodigoExisteEntreVivosAsync("ESCOLARIDADE", categoria.Id, Arg.Any<CancellationToken>())
            .Returns(true);

        Result resultado = await AtualizarCategoriaDocumentoCommandHandler.Handle(
            new AtualizarCategoriaDocumentoCommand(categoria.Id, "ESCOLARIDADE", "Escolaridade", null, 0),
            _repository, _unitOfWork, CancellationToken.None);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be(CategoriaDocumentoErrorCodes.CodigoJaExiste);
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Código inalterado não dispara consulta de unicidade")]
    public async Task Handle_CodigoInalterado_NaoConsultaUnicidade()
    {
        CategoriaDocumento categoria = Existente();
        _repository.ObterPorIdAsync(categoria.Id, Arg.Any<CancellationToken>()).Returns(categoria);

        Result resultado = await AtualizarCategoriaDocumentoCommandHandler.Handle(
            new AtualizarCategoriaDocumentoCommand(categoria.Id, "RENDA", "Renda", null, 0),
            _repository, _unitOfWork, CancellationToken.None);

        resultado.IsSuccess.Should().BeTrue();
        await _repository.DidNotReceive()
            .CodigoExisteEntreVivosAsync(Arg.Any<string>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Corrida no UPDATE vira CodigoJaExiste e descarta o rastreamento")]
    public async Task Handle_CorridaNoIndiceUnico_TraduzEDescartaRastreamento()
    {
        CategoriaDocumento categoria = Existente();
        _repository.ObterPorIdAsync(categoria.Id, Arg.Any<CancellationToken>()).Returns(categoria);
        _repository.CodigoExisteEntreVivosAsync("ESCOLARIDADE", categoria.Id, Arg.Any<CancellationToken>())
            .Returns(false);
        _unitOfWork.SalvarAlteracoesAsync(Arg.Any<CancellationToken>())
            .ThrowsAsync(ViolacaoDeUnicidade(CodigoVivoConstraint));

        Result resultado = await AtualizarCategoriaDocumentoCommandHandler.Handle(
            new AtualizarCategoriaDocumentoCommand(categoria.Id, "ESCOLARIDADE", "Escolaridade", null, 0),
            _repository, _unitOfWork, CancellationToken.None);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be(CategoriaDocumentoErrorCodes.CodigoJaExiste);
        _unitOfWork.Received(1).DescartarAlteracoesNaoSalvas();
    }

    private static DbUpdateException ViolacaoDeUnicidade(string restricao) =>
        new("violação sintética de teste", new PostgresException("violação sintética de teste", "ERROR", "ERROR", PostgresErrorCodes.UniqueViolation, constraintName: restricao));
    [Fact]
    public async Task Handle_NomeInvalidoECodigoRepetido_ReuneRecusas()
    {
        CategoriaDocumento categoria = Existente();
        _repository.ObterPorIdAsync(categoria.Id, Arg.Any<CancellationToken>()).Returns(categoria);
        _repository.CodigoExisteEntreVivosAsync("OUTRO", categoria.Id, Arg.Any<CancellationToken>()).Returns(true);
        Result resultado = await AtualizarCategoriaDocumentoCommandHandler.Handle(
            new(categoria.Id, "OUTRO", "", null, 0), _repository, _unitOfWork, CancellationToken.None);
        resultado.Errors.Select(erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("nome", CategoriaDocumentoErrorCodes.NomeObrigatorio), ("codigo", CategoriaDocumentoErrorCodes.CodigoJaExiste));
        categoria.Codigo.Valor.Should().Be("RENDA");
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }
}
