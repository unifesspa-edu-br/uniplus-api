namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Application.Commands.RecursosAcessibilidade;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;

public sealed class CriarRecursoAcessibilidadeCommandHandlerTests
{
    private readonly IRecursoAcessibilidadeRepository _repository = Substitute.For<IRecursoAcessibilidadeRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();

    private static CriarRecursoAcessibilidadeCommand ComandoValido() =>
        new("LEDOR", "Ledor", "Profissional que lê a prova ao candidato");

    [Fact]
    public async Task Handle_TodosOsCamposInvalidos_RetornaRecusasEmOrdem()
    {
        Result<Guid> resultado = await CriarRecursoAcessibilidadeCommandHandler.Handle(
            new CriarRecursoAcessibilidadeCommand("", "", new string('x', 2001)), _repository, _unitOfWork, CancellationToken.None);
        resultado.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            ("codigo", RecursoAcessibilidadeErrorCodes.CodigoObrigatorio), ("nome", RecursoAcessibilidadeErrorCodes.NomeObrigatorio),
            ("descricao", RecursoAcessibilidadeErrorCodes.DescricaoTamanho));
    }

    [Fact(DisplayName = "Nome livre cria o recurso, persiste e retorna o Id")]
    public async Task Handle_NomeLivre_CriaEPersiste()
    {
        _repository.NomeExisteEntreVivosAsync("Ledor", null, Arg.Any<CancellationToken>())
            .Returns(false);

        Result<Guid> resultado = await CriarRecursoAcessibilidadeCommandHandler.Handle(
            ComandoValido(), _repository, _unitOfWork, CancellationToken.None);

        resultado.IsSuccess.Should().BeTrue();
        resultado.Value.Should().NotBe(Guid.Empty);
        await _repository.Received(1).AdicionarAsync(Arg.Any<RecursoAcessibilidade>(), Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Código já existente entre vivos retorna conflito (CodigoJaExiste) sem persistir")]
    public async Task Handle_CodigoDuplicado_RetornaConflito()
    {
        _repository.CodigoExisteEntreVivosAsync("LEDOR", null, Arg.Any<CancellationToken>())
            .Returns(true);

        Result<Guid> resultado = await CriarRecursoAcessibilidadeCommandHandler.Handle(
            ComandoValido(), _repository, _unitOfWork, CancellationToken.None);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be(RecursoAcessibilidadeErrorCodes.CodigoJaExiste);
        resultado.Errors.Single().Field.Should().Be("codigo");
        await _repository.DidNotReceive().AdicionarAsync(Arg.Any<RecursoAcessibilidade>(), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Nome já existente entre vivos retorna conflito (NomeJaExiste) sem persistir")]
    public async Task Handle_NomeDuplicado_RetornaConflito()
    {
        _repository.NomeExisteEntreVivosAsync("Ledor", null, Arg.Any<CancellationToken>())
            .Returns(true);

        Result<Guid> resultado = await CriarRecursoAcessibilidadeCommandHandler.Handle(
            ComandoValido(), _repository, _unitOfWork, CancellationToken.None);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be(RecursoAcessibilidadeErrorCodes.NomeJaExiste);
        resultado.Errors.Single().Field.Should().Be("nome");
        await _repository.DidNotReceive().AdicionarAsync(Arg.Any<RecursoAcessibilidade>(), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Nome inválido (abaixo do mínimo) propaga o erro de domínio sem persistir")]
    public async Task Handle_NomeInvalido_RetornaErroSemPersistir()
    {
        _repository.NomeExisteEntreVivosAsync(Arg.Any<string>(), null, Arg.Any<CancellationToken>())
            .Returns(false);

        CriarRecursoAcessibilidadeCommand comando = ComandoValido() with { Nome = "A" };

        Result<Guid> resultado = await CriarRecursoAcessibilidadeCommandHandler.Handle(
            comando, _repository, _unitOfWork, CancellationToken.None);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be(RecursoAcessibilidadeErrorCodes.NomeTamanho);
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Nome recusado não é consultado e impede a gravação")]
    public async Task Handle_NomeInvalido_NaoConsultaNomeNemPersiste()
    {
        CriarRecursoAcessibilidadeCommand comando = ComandoValido() with { Nome = "A" };

        Result<Guid> resultado = await CriarRecursoAcessibilidadeCommandHandler.Handle(
            comando, _repository, _unitOfWork, CancellationToken.None);

        resultado.IsFailure.Should().BeTrue();
        await _repository.DidNotReceive().NomeExisteEntreVivosAsync(
            Arg.Any<string>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>());
        await _repository.DidNotReceive().AdicionarAsync(Arg.Any<RecursoAcessibilidade>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_CampoInvalidoERepeticoes_AcumulaEmOrdem()
    {
        _repository.CodigoExisteEntreVivosAsync("LEDOR", null, Arg.Any<CancellationToken>()).Returns(true);
        _repository.NomeExisteEntreVivosAsync("Ledor", null, Arg.Any<CancellationToken>()).Returns(true);
        Result<Guid> resultado = await CriarRecursoAcessibilidadeCommandHandler.Handle(
            ComandoValido() with { Descricao = new string('x', 2001) }, _repository, _unitOfWork, CancellationToken.None);
        resultado.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            ("descricao", RecursoAcessibilidadeErrorCodes.DescricaoTamanho), ("codigo", RecursoAcessibilidadeErrorCodes.CodigoJaExiste),
            ("nome", RecursoAcessibilidadeErrorCodes.NomeJaExiste));
        await _repository.DidNotReceive().AdicionarAsync(Arg.Any<RecursoAcessibilidade>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_CodigoENomeRepetidos_RetornaAmbosEmOrdem()
    {
        _repository.CodigoExisteEntreVivosAsync("LEDOR", null, Arg.Any<CancellationToken>()).Returns(true);
        _repository.NomeExisteEntreVivosAsync("Ledor", null, Arg.Any<CancellationToken>()).Returns(true);
        Result<Guid> resultado = await CriarRecursoAcessibilidadeCommandHandler.Handle(
            ComandoValido() with { Nome = "  Ledor  " }, _repository, _unitOfWork, CancellationToken.None);
        resultado.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            ("codigo", RecursoAcessibilidadeErrorCodes.CodigoJaExiste), ("nome", RecursoAcessibilidadeErrorCodes.NomeJaExiste));
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_CodigoInvalido_NaoConsultaCodigo()
    {
        Result<Guid> resultado = await CriarRecursoAcessibilidadeCommandHandler.Handle(
            ComandoValido() with { Codigo = "invalido" }, _repository, _unitOfWork, CancellationToken.None);
        resultado.IsFailure.Should().BeTrue();
        await _repository.DidNotReceive().CodigoExisteEntreVivosAsync(
            Arg.Any<string>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_CodigoInvalidoENomeRepetido_AcumulaEmOrdem()
    {
        _repository.NomeExisteEntreVivosAsync("Ledor", null, Arg.Any<CancellationToken>()).Returns(true);
        Result<Guid> resultado = await CriarRecursoAcessibilidadeCommandHandler.Handle(
            ComandoValido() with { Codigo = "invalido" }, _repository, _unitOfWork, CancellationToken.None);
        resultado.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            ("codigo", RecursoAcessibilidadeErrorCodes.CodigoFormatoInvalido), ("nome", RecursoAcessibilidadeErrorCodes.NomeJaExiste));
        await _repository.DidNotReceive().CodigoExisteEntreVivosAsync(
            Arg.Any<string>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }
}
