namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Application.Commands.TiposDeficiencia;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;

public sealed class CriarTipoDeficienciaCommandHandlerTests
{
    private const string Codigo = "DEFICIENCIA_VISUAL";

    private readonly ITipoDeficienciaRepository _repository = Substitute.For<ITipoDeficienciaRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();

    private static CriarTipoDeficienciaCommand ComandoValido() =>
        new(Codigo, "Visual", "Deficiência relacionada à visão");

    [Fact]
    public async Task Handle_TodosOsCamposInvalidos_RetornaRecusasEmOrdem()
    {
        Result<Guid> resultado = await CriarTipoDeficienciaCommandHandler.Handle(
            new CriarTipoDeficienciaCommand("", "", ""), _repository, _unitOfWork, CancellationToken.None);
        resultado.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            ("codigo", TipoDeficienciaErrorCodes.CodigoObrigatorio), ("nome", TipoDeficienciaErrorCodes.NomeObrigatorio),
            ("descricao", TipoDeficienciaErrorCodes.DescricaoObrigatoria));
    }

    [Fact(DisplayName = "Código e nome livres criam o tipo, persistem e retornam o Id")]
    public async Task Handle_CodigoENomeLivres_CriaEPersiste()
    {
        _repository.CodigoExisteEntreVivosAsync(Codigo, null, Arg.Any<CancellationToken>()).Returns(false);
        _repository.NomeExisteEntreVivosAsync("Visual", null, Arg.Any<CancellationToken>()).Returns(false);

        Result<Guid> resultado = await CriarTipoDeficienciaCommandHandler.Handle(
            ComandoValido(), _repository, _unitOfWork, CancellationToken.None);

        resultado.IsSuccess.Should().BeTrue();
        resultado.Value.Should().NotBe(Guid.Empty);
        await _repository.Received(1).AdicionarAsync(Arg.Any<TipoDeficiencia>(), Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Código já existente entre vivos retorna conflito (CodigoJaExiste) sem persistir")]
    public async Task Handle_CodigoDuplicado_RetornaConflito()
    {
        _repository.CodigoExisteEntreVivosAsync(Codigo, null, Arg.Any<CancellationToken>()).Returns(true);

        Result<Guid> resultado = await CriarTipoDeficienciaCommandHandler.Handle(
            ComandoValido(), _repository, _unitOfWork, CancellationToken.None);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be(TipoDeficienciaErrorCodes.CodigoJaExiste);
        resultado.Errors.Single().Field.Should().Be("codigo");
        await _repository.DidNotReceive().AdicionarAsync(Arg.Any<TipoDeficiencia>(), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Nome já existente entre vivos retorna conflito (NomeJaExiste) sem persistir")]
    public async Task Handle_NomeDuplicado_RetornaConflito()
    {
        _repository.CodigoExisteEntreVivosAsync(Codigo, null, Arg.Any<CancellationToken>()).Returns(false);
        _repository.NomeExisteEntreVivosAsync("Visual", null, Arg.Any<CancellationToken>()).Returns(true);

        Result<Guid> resultado = await CriarTipoDeficienciaCommandHandler.Handle(
            ComandoValido(), _repository, _unitOfWork, CancellationToken.None);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be(TipoDeficienciaErrorCodes.NomeJaExiste);
        resultado.Errors.Single().Field.Should().Be("nome");
        await _repository.DidNotReceive().AdicionarAsync(Arg.Any<TipoDeficiencia>(), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Código fora do formato propaga o erro de domínio sem consultar unicidade nem persistir")]
    public async Task Handle_CodigoInvalido_RetornaErroSemConsultarUnicidadeNemPersistir()
    {
        CriarTipoDeficienciaCommand comando = ComandoValido() with { Codigo = "deficiencia_visual" };

        Result<Guid> resultado = await CriarTipoDeficienciaCommandHandler.Handle(
            comando, _repository, _unitOfWork, CancellationToken.None);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be(TipoDeficienciaErrorCodes.CodigoFormatoInvalido);
        await _repository.DidNotReceive()
            .CodigoExisteEntreVivosAsync(Arg.Any<string>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Nome inválido propaga o erro de domínio sem consultar unicidade nem persistir")]
    public async Task Handle_NomeInvalido_RetornaErroSemConsultarUnicidadeNemPersistir()
    {
        CriarTipoDeficienciaCommand comando = ComandoValido() with { Nome = "A" };

        Result<Guid> resultado = await CriarTipoDeficienciaCommandHandler.Handle(
            comando, _repository, _unitOfWork, CancellationToken.None);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be(TipoDeficienciaErrorCodes.NomeTamanho);
        await _repository.DidNotReceive()
            .NomeExisteEntreVivosAsync(Arg.Any<string>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Código fora do formato e descrição ausente no mesmo payload acumulam as duas violações")]
    public async Task Handle_CodigoInvalidoEDescricaoAusente_AcumulaAsDuasViolacoes()
    {
        CriarTipoDeficienciaCommand comando = ComandoValido() with { Codigo = "1_DEFICIENCIA", Descricao = "" };

        Result<Guid> resultado = await CriarTipoDeficienciaCommandHandler.Handle(
            comando, _repository, _unitOfWork, CancellationToken.None);

        resultado.IsFailure.Should().BeTrue();
        resultado.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            ("codigo", TipoDeficienciaErrorCodes.CodigoFormatoInvalido), ("descricao", TipoDeficienciaErrorCodes.DescricaoObrigatoria));
    }

    [Fact(DisplayName = "Código, nome e descrição ausentes no mesmo payload acumulam as três violações")]
    public async Task Handle_TodosOsCamposAusentes_AcumulaAsTresViolacoes()
    {
        CriarTipoDeficienciaCommand comando = ComandoValido() with { Codigo = "", Nome = "", Descricao = "" };

        Result<Guid> resultado = await CriarTipoDeficienciaCommandHandler.Handle(
            comando, _repository, _unitOfWork, CancellationToken.None);

        resultado.IsFailure.Should().BeTrue();
        resultado.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            ("codigo", TipoDeficienciaErrorCodes.CodigoObrigatorio), ("nome", TipoDeficienciaErrorCodes.NomeObrigatorio),
            ("descricao", TipoDeficienciaErrorCodes.DescricaoObrigatoria));
    }

    [Fact]
    public async Task Handle_CampoInvalidoERepeticoes_AcumulaEmOrdem()
    {
        _repository.CodigoExisteEntreVivosAsync(Codigo, null, Arg.Any<CancellationToken>()).Returns(true);
        _repository.NomeExisteEntreVivosAsync("Visual", null, Arg.Any<CancellationToken>()).Returns(true);
        Result<Guid> resultado = await CriarTipoDeficienciaCommandHandler.Handle(
            ComandoValido() with { Descricao = "" }, _repository, _unitOfWork, CancellationToken.None);
        resultado.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            ("descricao", TipoDeficienciaErrorCodes.DescricaoObrigatoria), ("codigo", TipoDeficienciaErrorCodes.CodigoJaExiste),
            ("nome", TipoDeficienciaErrorCodes.NomeJaExiste));
        await _repository.DidNotReceive().AdicionarAsync(Arg.Any<TipoDeficiencia>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_CodigoENomeRepetidos_RetornaAmbosEmOrdem()
    {
        _repository.CodigoExisteEntreVivosAsync(Codigo, null, Arg.Any<CancellationToken>()).Returns(true);
        _repository.NomeExisteEntreVivosAsync("Visual", null, Arg.Any<CancellationToken>()).Returns(true);
        Result<Guid> resultado = await CriarTipoDeficienciaCommandHandler.Handle(
            ComandoValido() with { Nome = "  Visual  " }, _repository, _unitOfWork, CancellationToken.None);
        resultado.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            ("codigo", TipoDeficienciaErrorCodes.CodigoJaExiste), ("nome", TipoDeficienciaErrorCodes.NomeJaExiste));
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_CodigoInvalidoENomeRepetido_AcumulaEmOrdem()
    {
        _repository.NomeExisteEntreVivosAsync("Visual", null, Arg.Any<CancellationToken>()).Returns(true);
        Result<Guid> resultado = await CriarTipoDeficienciaCommandHandler.Handle(
            ComandoValido() with { Codigo = "invalido" }, _repository, _unitOfWork, CancellationToken.None);
        resultado.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            ("codigo", TipoDeficienciaErrorCodes.CodigoFormatoInvalido), ("nome", TipoDeficienciaErrorCodes.NomeJaExiste));
        await _repository.DidNotReceive().CodigoExisteEntreVivosAsync(
            Arg.Any<string>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }
}
