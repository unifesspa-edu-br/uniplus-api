namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Application.Abstractions.Storage;
using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosAPublicar;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Queries.DocumentosAPublicar;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// O cenário dos handlers do documento a publicar: as portas como doubles, o dono (rascunho ou processo) escolhido pelo
/// teste, as fases da versão publicada vigente (nenhuma, até o teste declarar) e o documento pendente do processo do cenário.
/// </summary>
internal sealed class CenarioDoDocumentoAPublicar
{
    public CenarioDoDocumentoAPublicar() => ComFasesPublicadas();

    public Guid ProcessoId { get; } = Guid.CreateVersion7();

    public Guid UnidadeDona { get; } = Guid.CreateVersion7();

    public IUnidadeDonaDoProcesso Donos { get; } = Substitute.For<IUnidadeDonaDoProcesso>();

    public IRascunhoDeProcessoSeletivoRepository Rascunhos { get; } = Substitute.For<IRascunhoDeProcessoSeletivoRepository>();

    public IProcessoSeletivoRepository Processos { get; } = Substitute.For<IProcessoSeletivoRepository>();

    public IDocumentoAPublicarRepository Documentos { get; } = Substitute.For<IDocumentoAPublicarRepository>();

    public IArmazenamentoDosArquivosVerificados Verificados { get; } = Substitute.For<IArmazenamentoDosArquivosVerificados>();

    public IAtoDoProcessoRepository Atos { get; } = Substitute.For<IAtoDoProcessoRepository>();

    public IUnitOfWork UnitOfWork { get; } = Substitute.For<IUnitOfWork>();

    public IUnidadeDaFaseNaVersaoVigente Fases { get; } = Substitute.For<IUnidadeDaFaseNaVersaoVigente>();

    public DecisoesDeAcessoDeTeste Decisoes { get; } =
        new("publicadora", PermissaoSelecao.ProcessosPublicar, PermissaoSelecao.DocumentosDaFasePublicar);

    public AlcanceDosDocumentosAPublicar Alcances =>
        new(Donos, Fases, new AcessoAPublicacaoDaFase(Decisoes.Verificador, Fases), Decisoes.Verificador);

    public RegistroDaLeituraDoDocumentoDeAto Registro => new(Decisoes.Verificador, Donos, Fases);

    public BloqueioDoProcessoSeletivo Bloqueio => new(Rascunhos, Processos);

    public CenarioDoDocumentoAPublicar ComRascunhoComoDono()
    {
        Donos.DoProcessoAsync(ProcessoId, Arg.Any<CancellationToken>()).Returns(UnidadeDona);
        Rascunhos.BloquearCompartilhadoAsync(ProcessoId, Arg.Any<CancellationToken>()).Returns(true);
        return this;
    }

    public CenarioDoDocumentoAPublicar ComProcessoPublicadoComoDono()
    {
        Donos.DoProcessoAsync(ProcessoId, Arg.Any<CancellationToken>()).Returns(UnidadeDona);
        Processos.ExisteAsync(ProcessoId, Arg.Any<CancellationToken>()).Returns(true);
        return this;
    }

    public CenarioDoDocumentoAPublicar ComFasesPublicadas(params FaseDaVersaoPublicada[] fases)
    {
        Fases.DoProcessoAsync(ProcessoId, Arg.Any<CancellationToken>()).Returns(fases);
        return this;
    }

    /// <summary>A fase que a rota dela resolve na versão publicada vigente.</summary>
    public CenarioDoDocumentoAPublicar ComFaseDaRota(Guid faseId, Guid? unidade = null)
    {
        Fases.DaFaseAsync(ProcessoId, faseId, Arg.Any<CancellationToken>()).Returns(UnidadeDaFase.Da(Fase(faseId, unidade ?? UnidadeDona)));
        return this;
    }

    public static FaseDaVersaoPublicada Fase(Guid faseId, Guid? unidade) => new()
    {
        Id = faseId,
        TipoFaseOrigemId = Guid.CreateVersion7(),
        Codigo = "RESULTADO",
        TipoFaseNome = "Resultado",
        UnidadeResponsavelOrigemId = unidade,
        Periodo = new JanelaDeTempo(null, null),
        Posicao = new PosicaoDaFaseNoCronograma(1, NoMesmoMomentoDaAnterior: false),
    };

    public static DocumentoAPublicar PendenteDaFase(Guid processoId, Guid faseId) =>
        DocumentoAPublicar.IniciarPendenteDaFase(
            processoId, faseId, "resultado", TiposDeMidiaDeArquivo.Pdf, TimeProvider.System, TimeSpan.FromMinutes(15)).Value!;

    public static DocumentoAPublicar Pendente(Guid processoId, string tipoDeMidia = TiposDeMidiaDeArquivo.Pdf) =>
        DocumentoAPublicar.IniciarPendente(
            processoId, FinalidadeDoDocumento.AnexoDoEdital, "Anexo I", tipoDeMidia, TimeProvider.System, TimeSpan.FromMinutes(15)).Value!;

    /// <summary>O documento pendente do processo do cenário, já gravado, sem objeto no armazenamento.</summary>
    public DocumentoAPublicar PendenteSemObjetoEnviado(string tipoDeMidia = TiposDeMidiaDeArquivo.Pdf)
    {
        DocumentoAPublicar documento = Pendente(ProcessoId, tipoDeMidia);
        Documentos.ObterPorIdAsync(documento.Id, Arg.Any<CancellationToken>()).Returns(documento);
        Documentos.ObterParaMutacaoAsync(documento.Id, Arg.Any<CancellationToken>()).Returns(documento);
        return documento;
    }

    /// <summary>Um anexo do resultado do processo do cenário, gerado e confirmado pelo sistema.</summary>
    public DocumentoAPublicar GeradoPeloSistema()
    {
        DocumentoAPublicar documento = AnexoDoResultado(ProcessoId);
        Documentos.ObterParaMutacaoAsync(documento.Id, Arg.Any<CancellationToken>()).Returns(documento);
        return documento;
    }

    public static DocumentoAPublicar AnexoDoResultado(Guid processoId)
    {
        DateTimeOffset geradoEm = new(2027, 1, 22, 14, 30, 0, TimeSpan.Zero);
        DocumentoAPublicar documento = DocumentoAPublicar.IniciarGerado(processoId, "Resultado preliminar – Anexo I", FormatoDeDocumento.Pdf, geradoEm.AddMinutes(10));
        documento.RegistrarGerado(2048, new string('a', 64), geradoEm);
        return documento;
    }

    /// <summary>O documento já gravado, depois de confirmado.</summary>
    public DocumentoAPublicar GravadoConfirmado(DocumentoAPublicar documento)
    {
        new DocumentoAPublicarConfirmadoDeTeste(documento)
            .Confirmar(2048, new string('a', 64), TimeProvider.System).IsSuccess.Should().BeTrue();
        Documentos.ObterPorIdAsync(documento.Id, Arg.Any<CancellationToken>()).Returns(documento);
        return documento;
    }

    /// <summary>O pedido de leitura pela rota da fase dada ou, sem fase, pela do processo.</summary>
    public Task<Result<AcessoDocumentoAPublicarDto>> AbrirAsync(Guid documentoId, Guid? faseDaRota) =>
        ObterAcessoDocumentoAPublicarQueryHandler.Handle(
            new ObterAcessoDocumentoAPublicarQuery(ProcessoId, documentoId, faseDaRota), Alcances, Registro, Documentos, Verificados,
            TimeProvider.System, CancellationToken.None);

    /// <summary>O documento pendente já gravado, com o objeto enviado ao armazenamento.</summary>
    public async Task<Result<DocumentoAPublicarDto>> ConfirmarAsync(Guid documentoId) =>
        (await ConfirmarEnvioDoDocumentoAPublicarCommandHandler.Handle(
            new ConfirmarEnvioDoDocumentoAPublicarCommand(ProcessoId, documentoId, "etag", FaseId: null),
            Bloqueio, Alcances, Documentos, UnitOfWork, CancellationToken.None)).Resposta;

    public Task<Result<IniciarEnvioDoDocumentoAPublicarDto>> IniciarAsync(
        string tipoDeMidia = TiposDeMidiaDeArquivo.Pdf, FinalidadeDoDocumento finalidade = FinalidadeDoDocumento.AnexoDoEdital) =>
        IniciarEnvioDoDocumentoAPublicarCommandHandler.Handle(
            new IniciarEnvioDoDocumentoAPublicarCommand(ProcessoId, finalidade.Codigo(), "Anexo I", tipoDeMidia, FaseId: null),
            Donos, Documentos, Verificados, UnitOfWork, TimeProvider.System, CancellationToken.None);

}
