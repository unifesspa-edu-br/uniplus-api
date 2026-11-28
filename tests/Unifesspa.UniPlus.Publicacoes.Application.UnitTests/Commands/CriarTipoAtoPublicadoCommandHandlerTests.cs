namespace Unifesspa.UniPlus.Publicacoes.Application.UnitTests.Commands;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Npgsql;

using NSubstitute;
using NSubstitute.ExceptionExtensions;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Publicacoes.Application.Commands.TiposAtoPublicado;
using Unifesspa.UniPlus.Publicacoes.Application.Persistence;
using Unifesspa.UniPlus.Publicacoes.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Publicacoes.Domain.Entities;
using Unifesspa.UniPlus.Publicacoes.Domain.Errors;
using Unifesspa.UniPlus.Publicacoes.Domain.Interfaces;

public sealed class CriarTipoAtoPublicadoCommandHandlerTests
{
    private static readonly DateOnly Inicio = new(2026, 1, 1);

    private readonly ITipoAtoPublicadoRepository _repository = Substitute.For<ITipoAtoPublicadoRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();

    [Fact(DisplayName = "Cria, persiste e commita quando não há sobreposição")]
    public async Task Handle_SemSobreposicao_Cria()
    {
        _repository.ExisteSobreposicaoDeVigenciaAsync(
            "EDITAL_ABERTURA", Inicio, null, null, Arg.Any<CancellationToken>())
            .Returns(false);

        Result<Guid> resultado = await CriarTipoAtoPublicadoCommandHandler.Handle(
            Comando(), _repository, _unitOfWork, CancellationToken.None);

        resultado.IsSuccess.Should().BeTrue();
        resultado.Value.Should().NotBe(Guid.Empty);
        await _repository.Received(1).AdicionarAsync(Arg.Any<TipoAtoPublicado>(), Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Recusa quando a janela intercepta uma versão viva do mesmo código")]
    public async Task Handle_ComSobreposicao_Falha()
    {
        _repository.ExisteSobreposicaoDeVigenciaAsync(
            Arg.Any<string>(), Arg.Any<DateOnly>(), Arg.Any<DateOnly?>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(true);

        Result<Guid> resultado = await CriarTipoAtoPublicadoCommandHandler.Handle(
            Comando(), _repository, _unitOfWork, CancellationToken.None);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be(TipoAtoPublicadoErrorCodes.VigenciaSobreposta);

        // Nada é escrito nem commitado: a recusa acontece antes de tocar o agregado.
        await _repository.DidNotReceive().AdicionarAsync(Arg.Any<TipoAtoPublicado>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Propaga o erro do agregado quando o código é inválido, sem consultar sobreposição — validação vence I/O")]
    public async Task Handle_ComCodigoInvalido_PropagaErroDeDominioSemConsultarSobreposicao()
    {
        Result<Guid> resultado = await CriarTipoAtoPublicadoCommandHandler.Handle(
            Comando() with { Codigo = "edital abertura" }, _repository, _unitOfWork, CancellationToken.None);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be(TipoAtoPublicadoErrorCodes.CodigoFormato);
        await _repository.DidNotReceive().ExisteSobreposicaoDeVigenciaAsync(
            Arg.Any<string>(), Arg.Any<DateOnly>(), Arg.Any<DateOnly?>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Acumula código inválido e nome ausente no mesmo lote")]
    public async Task Handle_ComDoisCamposInvalidos_AcumulaOsDois()
    {
        Result<Guid> resultado = await CriarTipoAtoPublicadoCommandHandler.Handle(
            Comando() with { Codigo = "edital abertura", Nome = "" }, _repository, _unitOfWork, CancellationToken.None);

        resultado.IsFailure.Should().BeTrue();
        resultado.Errors.Should().HaveCount(2);
        resultado.Errors.Should().Contain(e => e.Field == "codigo" && e.Error.Code == TipoAtoPublicadoErrorCodes.CodigoFormato);
        resultado.Errors.Should().Contain(e => e.Field == "nome" && e.Error.Code == TipoAtoPublicadoErrorCodes.NomeObrigatorio);
    }

    [Fact(DisplayName = "Código e nome omitidos são recusados como obrigatórios no mesmo lote")]
    public async Task Handle_ComCodigoENomeOmitidos_RecusaOsDois()
    {
        Result<Guid> resultado = await CriarTipoAtoPublicadoCommandHandler.Handle(
            Comando() with { Codigo = null, Nome = null }, _repository, _unitOfWork, CancellationToken.None);

        resultado.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            ("codigo", TipoAtoPublicadoErrorCodes.CodigoObrigatorio),
            ("nome", TipoAtoPublicadoErrorCodes.NomeObrigatorio));
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Atributo ausente é recusado como obrigatório, acumulado com o código inválido, sem consultar sobreposição")]
    public async Task Handle_ComAtributoAusenteECodigoInvalido_AcumulaSemIO()
    {
        Result<Guid> resultado = await CriarTipoAtoPublicadoCommandHandler.Handle(
            Comando() with { Codigo = "edital abertura", PublicavelComoAvulso = null, VigenciaInicio = null },
            _repository, _unitOfWork, CancellationToken.None);

        resultado.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            ("codigo", TipoAtoPublicadoErrorCodes.CodigoFormato),
            ("publicavelComoAvulso", CodigosDeValidacao.Obrigatorio),
            ("vigenciaInicio", CodigosDeValidacao.Obrigatorio));
        await _repository.DidNotReceive().ExisteSobreposicaoDeVigenciaAsync(
            Arg.Any<string>(), Arg.Any<DateOnly>(), Arg.Any<DateOnly?>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Atributo ausente não vira falso em silêncio: nada é criado")]
    public async Task Handle_ComEfeitoIrreversivelAusente_NaoCria()
    {
        Result<Guid> resultado = await CriarTipoAtoPublicadoCommandHandler.Handle(
            Comando() with { EfeitoIrreversivel = null }, _repository, _unitOfWork, CancellationToken.None);

        resultado.Errors.Should().ContainSingle(e => e.Field == "efeitoIrreversivel" && e.Error.Code == CodigosDeValidacao.Obrigatorio);
        await _repository.DidNotReceive().AdicionarAsync(Arg.Any<TipoAtoPublicado>(), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "A checagem de sobreposição recebe exatamente a janela do comando")]
    public async Task Handle_ConsultaComAJanelaInformada()
    {
        DateOnly fim = Inicio.AddYears(1);
        _repository.ExisteSobreposicaoDeVigenciaAsync(
            Arg.Any<string>(), Arg.Any<DateOnly>(), Arg.Any<DateOnly?>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(false);

        await CriarTipoAtoPublicadoCommandHandler.Handle(
            Comando() with { VigenciaFim = fim }, _repository, _unitOfWork, CancellationToken.None);

        await _repository.Received(1).ExisteSobreposicaoDeVigenciaAsync(
            "EDITAL_ABERTURA", Inicio, fim, null, Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Violação da exclusion constraint de vigência descarta o rastreamento antes de devolver o conflito")]
    public async Task Handle_ColisaoNaExclusionConstraint_DescartaRastreamentoERetornaConflito()
    {
        _repository.ExisteSobreposicaoDeVigenciaAsync(
            Arg.Any<string>(), Arg.Any<DateOnly>(), Arg.Any<DateOnly?>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(false);
        _unitOfWork.SalvarAlteracoesAsync(Arg.Any<CancellationToken>())
            .ThrowsAsync(new DbUpdateException(
                "conflito sintético de teste",
                new PostgresException("violação sintética de teste", "ERROR", "ERROR", "23P01", constraintName: RestricoesDoBanco.TipoDeAtoPublicadoCodigoVigencia)));

        Result<Guid> resultado = await CriarTipoAtoPublicadoCommandHandler.Handle(
            Comando(), _repository, _unitOfWork, CancellationToken.None);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be(TipoAtoPublicadoErrorCodes.VigenciaSobreposta);
        _unitOfWork.Received(1).DescartarAlteracoesNaoSalvas();
    }

    private static CriarTipoAtoPublicadoCommand Comando() =>
        new(
            Codigo: "EDITAL_ABERTURA",
            Nome: "Edital de abertura",
            CongelaConfiguracao: true,
            UnicoPorObjeto: true,
            EfeitoIrreversivel: false,
            EhResultado: false,
            PublicavelComoAvulso: false,
            ExigeAtoCorrigido: false,
            VigenciaInicio: Inicio);
}
