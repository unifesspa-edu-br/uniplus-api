namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Application.Commands.CondicoesAtendimento;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;

public sealed class CriarCondicaoAtendimentoCommandHandlerTests
{
    private readonly ICondicaoAtendimentoRepository _repository = Substitute.For<ICondicaoAtendimentoRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();

    private static CriarCondicaoAtendimentoCommand ComandoValido() =>
        new("DISLEXIA", "Dislexia", "Transtorno específico de aprendizagem");

    [Fact]
    public async Task Handle_TodosOsCamposInvalidos_RetornaRecusasEmOrdem()
    {
        Result<Guid> resultado = await CriarCondicaoAtendimentoCommandHandler.Handle(
            new CriarCondicaoAtendimentoCommand("", "", new string('x', 2001)), _repository, _unitOfWork, CancellationToken.None);
        resultado.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            ("codigo", CondicaoAtendimentoErrorCodes.CodigoObrigatorio), ("nome", CondicaoAtendimentoErrorCodes.NomeObrigatorio),
            ("descricao", CondicaoAtendimentoErrorCodes.DescricaoTamanho));
    }

    [Fact(DisplayName = "Código livre cria a condição, persiste e retorna o Id")]
    public async Task Handle_CodigoLivre_CriaEPersiste()
    {
        _repository.CodigoExisteEntreVivosAsync("DISLEXIA", null, Arg.Any<CancellationToken>())
            .Returns(false);

        Result<Guid> resultado = await CriarCondicaoAtendimentoCommandHandler.Handle(
            ComandoValido(), _repository, _unitOfWork, CancellationToken.None);

        resultado.IsSuccess.Should().BeTrue();
        resultado.Value.Should().NotBe(Guid.Empty);
        await _repository.Received(1).AdicionarAsync(Arg.Any<CondicaoAtendimentoEspecializado>(), Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Código já existente entre vivos retorna conflito (CodigoJaExiste) sem persistir")]
    public async Task Handle_CodigoDuplicado_RetornaConflito()
    {
        _repository.CodigoExisteEntreVivosAsync("DISLEXIA", null, Arg.Any<CancellationToken>())
            .Returns(true);

        Result<Guid> resultado = await CriarCondicaoAtendimentoCommandHandler.Handle(
            ComandoValido(), _repository, _unitOfWork, CancellationToken.None);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be(CondicaoAtendimentoErrorCodes.CodigoJaExiste);
        resultado.Errors.Single().Field.Should().Be("codigo");
        await _repository.DidNotReceive().AdicionarAsync(Arg.Any<CondicaoAtendimentoEspecializado>(), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Código fora do formato propaga o erro de domínio sem consultar unicidade nem persistir")]
    public async Task Handle_CodigoFormatoInvalido_RetornaErroSemConsultarUnicidadeNemPersistir()
    {
        CriarCondicaoAtendimentoCommand comando = ComandoValido() with { Codigo = "dislexia" };

        Result<Guid> resultado = await CriarCondicaoAtendimentoCommandHandler.Handle(
            comando, _repository, _unitOfWork, CancellationToken.None);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be(CondicaoAtendimentoErrorCodes.CodigoFormatoInvalido);
        await _repository.DidNotReceive()
            .CodigoExisteEntreVivosAsync(Arg.Any<string>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Código ausente e nome ausente no mesmo payload acumulam as duas violações")]
    public async Task Handle_CodigoENomeAusentes_AcumulaAsDuasViolacoes()
    {
        CriarCondicaoAtendimentoCommand comando = ComandoValido() with { Codigo = "", Nome = "" };

        Result<Guid> resultado = await CriarCondicaoAtendimentoCommandHandler.Handle(
            comando, _repository, _unitOfWork, CancellationToken.None);

        resultado.IsFailure.Should().BeTrue();
        resultado.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            ("codigo", CondicaoAtendimentoErrorCodes.CodigoObrigatorio), ("nome", CondicaoAtendimentoErrorCodes.NomeObrigatorio));
    }

    [Fact]
    public async Task Handle_CampoInvalidoERepeticoes_AcumulaEmOrdem()
    {
        _repository.CodigoExisteEntreVivosAsync("DISLEXIA", null, Arg.Any<CancellationToken>()).Returns(true);
        Result<Guid> resultado = await CriarCondicaoAtendimentoCommandHandler.Handle(
            ComandoValido() with { Nome = "", Descricao = new string('x', 2001) }, _repository, _unitOfWork, CancellationToken.None);
        resultado.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            ("nome", CondicaoAtendimentoErrorCodes.NomeObrigatorio), ("descricao", CondicaoAtendimentoErrorCodes.DescricaoTamanho),
            ("codigo", CondicaoAtendimentoErrorCodes.CodigoJaExiste));
        await _repository.DidNotReceive().AdicionarAsync(Arg.Any<CondicaoAtendimentoEspecializado>(), Arg.Any<CancellationToken>());
    }
}
