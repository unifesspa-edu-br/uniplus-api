namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Application.Commands.OfertasCurso;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Governance.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// O curso, o local e a unidade omitidos ou nulos são recusados como obrigatórios, todos juntos e com as demais recusas
/// da oferta; o informado é sempre consultado, e o que não existe segue recusado como inexistente na mesma resposta.
/// </summary>
public sealed class CriarOfertaCursoReferenciasAusentesTests
{
    private readonly IOfertaCursoRepository _repository = Substitute.For<IOfertaCursoRepository>();
    private readonly ICursoRepository _cursoRepository = Substitute.For<ICursoRepository>();
    private readonly ILocalOfertaRepository _localOfertaRepository = Substitute.For<ILocalOfertaRepository>();
    private readonly IUnidadeReader _unidadeReader = Substitute.For<IUnidadeReader>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();

    private static CriarOfertaCursoCommand Comando(Guid? cursoId, Guid? localOfertaId, Guid? unidadeId, string? codigo = "ENF_BACHARELADO_MARABA") =>
        new(cursoId, localOfertaId, unidadeId, codigo, "REGULAR",
            RegimeDeFuncionamento: "EXTENSIVO", RegimeDeTurno: "REGULAR", Turnos: ["MATUTINO"]);

    private static (string? Campo, string Codigo)[] Recusas(Result<Guid> resultado) =>
        [.. resultado.Errors.Select(static e => (e.Field, e.Error.Code))];

    private Task<Result<Guid>> HandleAsync(CriarOfertaCursoCommand comando) =>
        CriarOfertaCursoCommandHandler.Handle(
            comando, new ConferenciaDasReferenciasDaOferta(_cursoRepository, _localOfertaRepository, _unidadeReader),
            _repository, _unitOfWork, CancellationToken.None);

    private static readonly DateTimeOffset Agora = new(2026, 7, 1, 12, 0, 0, TimeSpan.Zero);

    private void PrepararReferenciasVivas()
    {
        _cursoRepository.ObterPorIdParaLeituraAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(Curso.Criar("ENG_CIVIL", "Engenharia Civil", "Bacharelado", "Graduação", null).ValorEsperado());
        _localOfertaRepository.ObterPorIdParaLeituraAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(LocalOferta.Criar(new("CAMPUS_SEDE", null, "1504208", "Marabá", "PA", null, null), Agora).ValorEsperado());
        _unidadeReader.ObterPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(
            new UnidadeView(Guid.CreateVersion7(), "FACET", "FACET", "facet", "Faculdade de Computação e Engenharia Elétrica",
                null, "Faculdade", UnidadeAcademica: true, UnidadeSuperiorId: null));
    }

    private async Task ConferirNadaGravadoAsync()
    {
        await _repository.DidNotReceive().AdicionarAsync(Arg.Any<OfertaCurso>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Theory(DisplayName = "Identificador omitido ou nulo é recusado como obrigatório no próprio campo, e os informados são consultados")]
    [InlineData(0, "cursoId")]
    [InlineData(1, "localOfertaId")]
    [InlineData(2, "unidadeOfertanteOrigemId")]
    public async Task Handle_IdentificadorAusente_RecusaComoObrigatorio(int posicao, string campo)
    {
        PrepararReferenciasVivas();
        Guid?[] ids = [Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7()];
        ids[posicao] = null;

        Result<Guid> resultado = await HandleAsync(Comando(ids[0], ids[1], ids[2]));

        Recusas(resultado).Should().Equal((campo, CodigosDeValidacao.Obrigatorio));
        await ConferirNadaGravadoAsync();
    }

    [Fact(DisplayName = "Curso, local, unidade e código ausentes saem juntos, na ordem do pedido")]
    public async Task Handle_QuatroCamposAusentes_RecusaOsQuatroJuntos()
    {
        Result<Guid> resultado = await HandleAsync(Comando(null, null, null, codigo: null));

        Recusas(resultado).Should().Equal(
            ("cursoId", CodigosDeValidacao.Obrigatorio),
            ("localOfertaId", CodigosDeValidacao.Obrigatorio),
            ("unidadeOfertanteOrigemId", CodigosDeValidacao.Obrigatorio),
            ("codigo", OfertaCursoErrorCodes.CodigoObrigatorio));
        await _cursoRepository.DidNotReceive().ObterPorIdParaLeituraAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        await ConferirNadaGravadoAsync();
    }

    [Fact(DisplayName = "Identificador ausente e código com formato inválido saem na mesma resposta")]
    public async Task Handle_IdentificadorAusenteEOutraRecusa_AcumulaAsDuas()
    {
        PrepararReferenciasVivas();

        Result<Guid> resultado = await HandleAsync(Comando(Guid.CreateVersion7(), null, Guid.CreateVersion7(), codigo: "enf-maraba"));

        Recusas(resultado).Should().Equal(
            ("localOfertaId", CodigosDeValidacao.Obrigatorio),
            ("codigo", OfertaCursoErrorCodes.CodigoFormatoInvalido));
        await ConferirNadaGravadoAsync();
    }

    [Fact(DisplayName = "Local ausente e curso informado que não existe saem juntos")]
    public async Task Handle_LocalAusenteECursoInexistente_RecusaOsDois()
    {
        PrepararReferenciasVivas();
        _cursoRepository.ObterPorIdParaLeituraAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns((Curso?)null);

        Result<Guid> resultado = await HandleAsync(Comando(Guid.CreateVersion7(), null, Guid.CreateVersion7()));

        Recusas(resultado).Should().Equal(
            ("cursoId", OfertaCursoErrorCodes.CursoInexistenteOuRemovido),
            ("localOfertaId", CodigosDeValidacao.Obrigatorio));
        await ConferirNadaGravadoAsync();
    }

    [Fact(DisplayName = "Código aceito que já está em uso sai junto da recusa de identificador ausente, por último")]
    public async Task Handle_IdentificadorAusenteECodigoEmUso_RecusaOsDoisComOCodigoPorUltimo()
    {
        PrepararReferenciasVivas();
        _repository.CodigoExisteEntreVivosAsync("ENF_BACHARELADO_MARABA", null, Arg.Any<CancellationToken>()).Returns(true);

        Result<Guid> resultado = await HandleAsync(Comando(Guid.CreateVersion7(), null, Guid.CreateVersion7()));

        Recusas(resultado).Should().Equal(
            ("localOfertaId", CodigosDeValidacao.Obrigatorio),
            ("codigo", OfertaCursoErrorCodes.CodigoJaEmUso));
        await ConferirNadaGravadoAsync();
    }

    [Fact(DisplayName = "Código com formato inválido não consulta o uso e não oculta o curso informado que não existe")]
    public async Task Handle_CodigoInvalido_NaoConsultaOUso()
    {
        PrepararReferenciasVivas();

        await HandleAsync(Comando(Guid.CreateVersion7(), null, Guid.CreateVersion7(), codigo: "enf-maraba"));

        await _repository.DidNotReceiveWithAnyArgs().CodigoExisteEntreVivosAsync(default!, default, default);
    }

    [Fact(DisplayName = "Código com formato inválido não oculta o curso informado que não existe")]
    public async Task Handle_CodigoInvalidoECursoInexistente_RecusaOsDois()
    {
        PrepararReferenciasVivas();
        _cursoRepository.ObterPorIdParaLeituraAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns((Curso?)null);

        Result<Guid> resultado = await HandleAsync(Comando(Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(), codigo: "enf-maraba"));

        Recusas(resultado).Should().Equal(
            ("cursoId", OfertaCursoErrorCodes.CursoInexistenteOuRemovido),
            ("codigo", OfertaCursoErrorCodes.CodigoFormatoInvalido));
        await ConferirNadaGravadoAsync();
    }

    [Fact(DisplayName = "Curso, local e unidade informados que não existem saem juntos, cada um com a recusa de inexistente")]
    public async Task Handle_TresReferenciasInexistentes_RecusaAsTresJuntas()
    {
        _cursoRepository.ObterPorIdParaLeituraAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns((Curso?)null);
        _localOfertaRepository.ObterPorIdParaLeituraAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns((LocalOferta?)null);
        _unidadeReader.ObterPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns((UnidadeView?)null);

        Result<Guid> resultado = await HandleAsync(Comando(Guid.Empty, Guid.CreateVersion7(), Guid.CreateVersion7()));

        Recusas(resultado).Should().Equal(
            ("cursoId", OfertaCursoErrorCodes.CursoInexistenteOuRemovido),
            ("localOfertaId", OfertaCursoErrorCodes.LocalOfertaInexistenteOuRemovido),
            ("unidadeOfertanteOrigemId", OfertaCursoErrorCodes.UnidadeOfertanteInexistente));
        await ConferirNadaGravadoAsync();
    }
}
