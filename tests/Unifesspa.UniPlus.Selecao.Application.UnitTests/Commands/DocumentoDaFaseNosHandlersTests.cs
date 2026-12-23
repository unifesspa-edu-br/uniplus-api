namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosAPublicar;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Queries.DocumentosAPublicar;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>
/// Os comandos do envio nas rotas de uma fase e da unidade dona do processo: o documento da rota da fase nasce ligado a ela,
/// cada rota alcança só o que é dela, e o resto tem a resposta do inexistente, sem gravar nem assinar endereço.
/// </summary>
public sealed class DocumentoDaFaseNosHandlersTests
{
    private readonly CenarioDoDocumentoAPublicar _cenario = new CenarioDoDocumentoAPublicar().ComProcessoPublicadoComoDono();
    private readonly Guid _faseId = Guid.CreateVersion7();

    public DocumentoDaFaseNosHandlersTests()
    {
        _cenario.ComFaseDaRota(_faseId);
        _cenario.Verificados.GerarUrlDeEnvioAsync(default!, default!, default, default).ReturnsForAnyArgs("https://armazenamento.teste/envio");
    }

    [Fact(DisplayName = "O envio pela rota da fase cria documento de ato ligado à fase, ainda que o pedido traga outra finalidade")]
    public async Task Iniciar_ComFase_CriaDocumentoDeAtoDaFase()
    {
        (await IniciarAsync("resultado", TiposDeMidiaDeArquivo.Pdf)).IsSuccess.Should().BeTrue();

        await _cenario.Documentos.Received(1).AdicionarAsync(
            Arg.Is<DocumentoAPublicar>(d => d.FaseId == _faseId && d.Finalidade == FinalidadeDoDocumento.DocumentoDeAto), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "O envio pela rota da fase recusa junto o nome e o tipo de mídia inválidos, sem criar documento")]
    public async Task Iniciar_ComFase_SomaAsRecusas()
    {
        Result<IniciarEnvioDoDocumentoAPublicarDto> resultado = await IniciarAsync("a/b", "image/png");

        resultado.Errors.Select(static e => e.Error.Code).Should().BeEquivalentTo(
            DocumentoAPublicarErrorCodes.TipoDeMidiaNaoAceito, DocumentoAPublicarErrorCodes.NomeArquivoInvalido);
        await _cenario.Documentos.DidNotReceiveWithAnyArgs().AdicionarAsync(default!, default);
    }

    [Fact(DisplayName = "A rota da fase confirma e remove o arquivo enviado para ela")]
    public async Task ConfirmarERemover_ArquivoDaFase()
    {
        DocumentoAPublicar documento = Gravado(_faseId);

        (await ConfirmarAsync(documento.Id, _faseId)).Value!.FaseId.Should().Be(_faseId);
        (await RemoverAsync(documento.Id, _faseId)).IsSuccess.Should().BeTrue();
        _cenario.Documentos.Received(1).Remover(documento);
    }

    [Fact(DisplayName = "A rota da fase não confirma quando a unidade da fase muda entre a decisão da rota e o bloqueio")]
    public async Task Confirmar_UnidadeDaFaseMudaAntesDoBloqueio_Recusa() =>
        await ExigirRecusaDepoisDaMudancaDeUnidadeAsync(_faseId, async id => (await ConfirmarAsync(id, _faseId)).Error!);

    [Fact(DisplayName = "A rota da fase não remove quando a unidade da fase muda entre a decisão da rota e o bloqueio")]
    public async Task Remover_UnidadeDaFaseMudaAntesDoBloqueio_Recusa() =>
        await ExigirRecusaDepoisDaMudancaDeUnidadeAsync(_faseId, async id => (await RemoverAsync(id, _faseId)).Error!);

    [Fact(DisplayName = "A rota do processo não confirma quando a unidade dona muda entre a decisão da rota e o bloqueio")]
    public async Task Confirmar_UnidadeDonaMudaAntesDoBloqueio_Recusa() =>
        await ExigirRecusaDepoisDaMudancaDeUnidadeAsync(null, async id => (await ConfirmarAsync(id, faseId: null)).Error!);

    [Fact(DisplayName = "A rota do processo não remove quando a unidade dona muda entre a decisão da rota e o bloqueio")]
    public async Task Remover_UnidadeDonaMudaAntesDoBloqueio_Recusa() =>
        await ExigirRecusaDepoisDaMudancaDeUnidadeAsync(null, async id => (await RemoverAsync(id, faseId: null)).Error!);

    private async Task ExigirRecusaDepoisDaMudancaDeUnidadeAsync(Guid? faseDaRota, Func<Guid, Task<DomainError>> operar)
    {
        DocumentoAPublicar documento = Gravado(faseDaRota);
        Guid unidadeNova = Guid.CreateVersion7();
        _cenario.Decisoes.NaUnidade(PermissaoSelecao.DocumentosDaFasePublicar, _cenario.UnidadeDona)
            .NaUnidade(PermissaoSelecao.ProcessosPublicar, _cenario.UnidadeDona);
        _cenario.ComFaseDaRota(_faseId, unidadeNova);
        if (faseDaRota is null)
        {
            _cenario.Donos.DoProcessoAsync(_cenario.ProcessoId, Arg.Any<CancellationToken>()).Returns(unidadeNova);
        }

        (await operar(documento.Id)).Code.Should().Be(AcessoAoProcesso.NaoEncontrado().Code);

        await _cenario.Documentos.DidNotReceiveWithAnyArgs().ObterParaMutacaoAsync(default, default);
        _cenario.Documentos.DidNotReceiveWithAnyArgs().Remover(default!);
        await _cenario.UnitOfWork.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
    }

    [Fact(DisplayName = "A rota da fase não confirma, não remove nem abre o arquivo da unidade dona ou de outra fase")]
    public async Task ArquivoAlheio_RespondeComoInexistente()
    {
        await ExigirForaDoAlcanceAsync(_faseId, Gravado(null), Gravado(Guid.CreateVersion7()));
    }

    [Fact(DisplayName = "A unidade dona confirma, abre e remove o arquivo sem fase e o das fases que ela conduz")]
    public async Task RotaDaDona_AlcancaOsDoProcessoEOsDasFasesDela()
    {
        _cenario.ComFasesPublicadas(CenarioDoDocumentoAPublicar.Fase(_faseId, _cenario.UnidadeDona));

        foreach (DocumentoAPublicar documento in new[] { Gravado(null), Gravado(_faseId) })
        {
            (await ConfirmarAsync(documento.Id, faseId: null)).IsSuccess.Should().BeTrue();
            (await AbrirAsync(documento.Id, faseId: null)).Error!.Code.Should().Be(DocumentoAPublicarErrorCodes.NaoConfirmado);
            (await RemoverAsync(documento.Id, faseId: null)).IsSuccess.Should().BeTrue();
        }
    }

    [Fact(DisplayName = "A unidade dona não confirma, não remove nem abre o arquivo de fase de outra unidade ou que a versão vigente não declara")]
    public async Task RotaDaDona_ArquivoDeFaseAlheia_RespondeComoInexistente()
    {
        Guid deOutraUnidade = Guid.CreateVersion7();
        _cenario.ComFasesPublicadas(CenarioDoDocumentoAPublicar.Fase(deOutraUnidade, Guid.CreateVersion7()));

        await ExigirForaDoAlcanceAsync(faseDaRota: null, Gravado(deOutraUnidade), Gravado(Guid.CreateVersion7()));
    }

    private async Task ExigirForaDoAlcanceAsync(Guid? faseDaRota, params DocumentoAPublicar[] alheios)
    {
        foreach (DocumentoAPublicar alheio in alheios)
        {
            (await ConfirmarAsync(alheio.Id, faseDaRota)).Error!.Code.Should().Be(DocumentoAPublicarErrorCodes.NaoEncontrado);
            (await RemoverAsync(alheio.Id, faseDaRota)).Error!.Code.Should().Be(DocumentoAPublicarErrorCodes.NaoEncontrado);
            (await AbrirAsync(alheio.Id, faseDaRota)).Error!.Code.Should().Be(DocumentoAPublicarErrorCodes.NaoEncontrado);
            alheio.Situacao.Should().Be(StatusArquivoEnviado.Pendente);
        }

        _cenario.Documentos.DidNotReceiveWithAnyArgs().Remover(default!);
        await _cenario.UnitOfWork.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
        await _cenario.Verificados.DidNotReceiveWithAnyArgs().GerarUrlDeLeituraAsync(default!, default!, default, default);
    }

    private DocumentoAPublicar Gravado(Guid? faseId)
    {
        DocumentoAPublicar documento = faseId is { } fase
            ? CenarioDoDocumentoAPublicar.PendenteDaFase(_cenario.ProcessoId, fase)
            : CenarioDoDocumentoAPublicar.Pendente(_cenario.ProcessoId);
        _cenario.Documentos.ObterPorIdAsync(documento.Id, Arg.Any<CancellationToken>()).Returns(documento);
        _cenario.Documentos.ObterParaMutacaoAsync(documento.Id, Arg.Any<CancellationToken>()).Returns(documento);
        _cenario.Atos.ListarDocumentosJaUsadosAsync(_cenario.ProcessoId, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new HashSet<Guid>());
        return documento;
    }

    private Task<Result<IniciarEnvioDoDocumentoAPublicarDto>> IniciarAsync(string nome, string tipoDeMidia) =>
        IniciarEnvioDoDocumentoAPublicarCommandHandler.Handle(
            new(_cenario.ProcessoId, FinalidadeDoDocumento.AnexoDoEdital.Codigo(), nome, tipoDeMidia, _faseId),
            _cenario.Donos, _cenario.Documentos, _cenario.Verificados, _cenario.UnitOfWork, TimeProvider.System, CancellationToken.None);

    private async Task<Result<DocumentoAPublicarDto>> ConfirmarAsync(Guid documentoId, Guid? faseId) =>
        (await ConfirmarEnvioDoDocumentoAPublicarCommandHandler.Handle(
            new(_cenario.ProcessoId, documentoId, "etag", faseId), _cenario.Bloqueio, _cenario.Alcances, _cenario.Documentos,
            _cenario.UnitOfWork, CancellationToken.None)).Resposta;

    private async Task<Result> RemoverAsync(Guid documentoId, Guid? faseId) =>
        (await RemoverDocumentoAPublicarCommandHandler.Handle(
            new(_cenario.ProcessoId, documentoId, faseId), _cenario.Bloqueio, _cenario.Alcances, _cenario.Documentos,
            _cenario.Atos, _cenario.UnitOfWork, CancellationToken.None)).Resposta;

    private Task<Result<AcessoDocumentoAPublicarDto>> AbrirAsync(Guid documentoId, Guid? faseId) =>
        ObterAcessoDocumentoAPublicarQueryHandler.Handle(
            new(_cenario.ProcessoId, documentoId, faseId), _cenario.Alcances, _cenario.Documentos, _cenario.Verificados, TimeProvider.System,
            CancellationToken.None);
}
