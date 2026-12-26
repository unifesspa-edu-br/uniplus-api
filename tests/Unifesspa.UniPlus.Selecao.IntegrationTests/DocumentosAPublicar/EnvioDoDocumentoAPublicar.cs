namespace Unifesspa.UniPlus.Selecao.IntegrationTests.DocumentosAPublicar;

using System.Net.Http.Headers;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Options;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Storage;
using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosAPublicar;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Mappings;
using Unifesspa.UniPlus.Selecao.Application.Queries.DocumentosAPublicar;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

/// <summary>
/// O dono do documento — um processo seletivo gravado, ou só o rascunho dele, sem linha de processo — e os colaboradores
/// reais com que o envio direto do documento a publicar é percorrido, sem o pipeline HTTP: iniciar, enviar o conteúdo à
/// URL pré-assinada, confirmar e pedir o acesso.
/// </summary>
internal sealed class EnvioDoDocumentoAPublicar : IAsyncDisposable
{
    private static readonly TimeSpan EsperaPeloBloqueio = TimeSpan.FromSeconds(10);

    private readonly ProcessoSeletivoRepository _processos;
    private readonly IArmazenamentoDosArquivosVerificados _storage;
    private readonly Dictionary<Guid, string> _etags = [];

    private EnvioDoDocumentoAPublicar(UniPlusDbContext context, Guid processoId, IArmazenamentoDosArquivosVerificados storage)
    {
        Context = context;
        ProcessoId = processoId;
        Documentos = new DocumentoAPublicarRepository(context);
        _processos = ProcessoSeletivoRepositoryDeTeste.Criar(context);
        _storage = storage;
    }

    public UniPlusDbContext Context { get; }

    /// <summary>A identidade do dono: a do processo gravado ou a do rascunho que ainda não virou processo.</summary>
    public Guid ProcessoId { get; }

    public DocumentoAPublicarRepository Documentos { get; }

    /// <summary>O bloqueio do dono que a confirmação adquire, com espera suficiente para aguardar quem a retém.</summary>
    public BloqueioDoProcessoSeletivo Bloqueio => new(
        new RascunhoDeProcessoSeletivoRepository(Context, Options.Create(new TravaDoProcessoOptions { EsperaMaxima = EsperaPeloBloqueio })),
        _processos);

    private AlcanceDosDocumentosAPublicar Alcances
    {
        get
        {
            IVerificadorDeAcesso verificador = QuemPublica();
            UnidadeDaFaseNaVersaoVigente fases = new(Context, TimeProvider.System);
            return new(new UnidadeDonaDoProcesso(Context), fases, new AcessoAPublicacaoDaFase(verificador, fases), verificador);
        }
    }

    private RegistroDaLeituraDoDocumentoDeAto Registro =>
        new(QuemPublica(), new UnidadeDonaDoProcesso(Context), new UnidadeDaFaseNaVersaoVigente(Context, TimeProvider.System));

    // A permissão de quem chama é assunto dos testes das rotas; aqui o que se prova é o envio contra o banco.
    private static IVerificadorDeAcesso QuemPublica()
    {
        IVerificadorDeAcesso verificador = Substitute.For<IVerificadorDeAcesso>();
        verificador.ExigirAsync(default!, default, default).ReturnsForAnyArgs(ResultadoDoAcesso.Permitido);
        return verificador;
    }

    public static async Task<EnvioDoDocumentoAPublicar> NovoAsync(ProcessoSeletivoDbFixture db, IArmazenamentoDosArquivosVerificados storage)
    {
        ArgumentNullException.ThrowIfNull(db);
        UniPlusDbContext context = db.CreateDbContext();
        return new EnvioDoDocumentoAPublicar(context, (await ProcessoSeletivoDeTeste.GravarAsync(context, "PS 2026 — SiSU")).Id, storage);
    }

    /// <summary>O rascunho gravado e nenhuma linha de processo: o dono antes da primeira publicação.</summary>
    public static async Task<EnvioDoDocumentoAPublicar> NovoDeRascunhoAsync(ProcessoSeletivoDbFixture db, IArmazenamentoDosArquivosVerificados storage)
    {
        ArgumentNullException.ThrowIfNull(db);
        Guid rascunhoId = await RascunhosSemeadosParaTeste.SemearRascunhoAsync(db, Guid.CreateVersion7());
        return new EnvioDoDocumentoAPublicar(db.CreateDbContext(), rascunhoId, storage);
    }

    /// <summary>O processo excluído logicamente, que mantém a linha e os documentos mas está fora de alcance.</summary>
    public static async Task<EnvioDoDocumentoAPublicar> NovoDeProcessoExcluidoAsync(ProcessoSeletivoDbFixture db, IArmazenamentoDosArquivosVerificados storage)
    {
        ArgumentNullException.ThrowIfNull(db);
        ProcessoSeletivo processo = await RascunhosSemeadosParaTeste.SemearProcessoExcluidoAsync(db, Guid.CreateVersion7());
        return new EnvioDoDocumentoAPublicar(db.CreateDbContext(), processo.Id, storage);
    }

    /// <summary>Um identificador que não é de rascunho nem de processo.</summary>
    public static EnvioDoDocumentoAPublicar NovoSemDono(ProcessoSeletivoDbFixture db, IArmazenamentoDosArquivosVerificados storage)
    {
        ArgumentNullException.ThrowIfNull(db);
        return new EnvioDoDocumentoAPublicar(db.CreateDbContext(), Guid.CreateVersion7(), storage);
    }

    /// <summary>O mesmo dono e o mesmo armazenamento, sobre uma conexão nova: o que o banco guardou, sem o rastreamento do contexto anterior.</summary>
    public EnvioDoDocumentoAPublicar EmNovoContexto(ProcessoSeletivoDbFixture db)
    {
        ArgumentNullException.ThrowIfNull(db);
        return new EnvioDoDocumentoAPublicar(db.CreateDbContext(), ProcessoId, _storage);
    }

    public static async Task<string> EnviarAsync(Uri urlDeUpload, byte[] conteudo, string tipoDeMidia = TiposDeMidiaDeArquivo.Pdf)
    {
        using HttpClient http = new();
        using ByteArrayContent corpo = new(conteudo);
        corpo.Headers.ContentType = new MediaTypeHeaderValue(tipoDeMidia);
        using HttpResponseMessage resposta = await http.PutAsync(urlDeUpload, corpo);
        resposta.EnsureSuccessStatusCode();
        return resposta.Headers.ETag?.Tag ?? throw new InvalidOperationException("O envio não retornou ETag.");
    }

    public string? ETag(Guid documentoId) => _etags.GetValueOrDefault(documentoId);

    public Task<Result<IniciarEnvioDoDocumentoAPublicarDto>> TentarIniciarAsync(
        FinalidadeDoDocumento finalidade = FinalidadeDoDocumento.DocumentoDoEdital,
        string nomeArquivo = "edital.pdf",
        string tipoDeMidia = TiposDeMidiaDeArquivo.Pdf) =>
        IniciarEnvioDoDocumentoAPublicarCommandHandler.Handle(
            new IniciarEnvioDoDocumentoAPublicarCommand(ProcessoId, finalidade.Codigo(), nomeArquivo, tipoDeMidia, FaseId: null),
            new UnidadeDonaDoProcesso(Context), Documentos, _storage, Context, TimeProvider.System, CancellationToken.None);

    public async Task<IniciarEnvioDoDocumentoAPublicarDto> IniciarAsync(
        FinalidadeDoDocumento finalidade = FinalidadeDoDocumento.DocumentoDoEdital,
        string nomeArquivo = "edital.pdf",
        string tipoDeMidia = TiposDeMidiaDeArquivo.Pdf)
    {
        Result<IniciarEnvioDoDocumentoAPublicarDto> iniciar = await TentarIniciarAsync(finalidade, nomeArquivo, tipoDeMidia);
        iniciar.IsSuccess.Should().BeTrue(iniciar.Error?.Message);
        return iniciar.Value!;
    }

    public async Task<IniciarEnvioDoDocumentoAPublicarDto> IniciarEEnviarAsync(
        byte[] conteudo,
        string tipoDeMidia = TiposDeMidiaDeArquivo.Pdf,
        FinalidadeDoDocumento finalidade = FinalidadeDoDocumento.DocumentoDoEdital,
        string nomeArquivo = "edital.pdf")
    {
        IniciarEnvioDoDocumentoAPublicarDto iniciar = await IniciarAsync(finalidade, nomeArquivo, tipoDeMidia);
        _etags[iniciar.DocumentoAPublicarId] = await EnviarAsync(iniciar.UrlUpload, conteudo, tipoDeMidia);
        return iniciar;
    }

    public async Task<Result<DocumentoAPublicarDto>> ConfirmarAsync(Guid documentoId, string? etag = null)
    {
        (Result<DocumentoAPublicarDto> resposta, _) = await ConfirmarEnvioDoDocumentoAPublicarCommandHandler.Handle(
            new ConfirmarEnvioDoDocumentoAPublicarCommand(ProcessoId, documentoId, etag ?? _etags.GetValueOrDefault(documentoId), FaseId: null),
            Bloqueio, Alcances, Documentos, Context, CancellationToken.None);
        return resposta;
    }

    public async Task<Result<DocumentoAPublicarDto>> ConfirmarNaTransacaoAsync(Guid documentoId, string? etag = null)
    {
        await using IDbContextTransaction transacao = await Context.Database.BeginTransactionAsync();
        Result<DocumentoAPublicarDto> resultado = await ConfirmarAsync(documentoId, etag);
        await transacao.CommitAsync();
        return resultado;
    }

    public async Task<DocumentoAPublicarDto> RegistrarVerificadoAsync(Guid documentoId, byte[] conteudo)
    {
        DocumentoAPublicar documento = (await Documentos.ObterPorIdAsync(documentoId, CancellationToken.None))!;
        string hash = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(conteudo));
        await new EnvioDoDocumentoParaVerificacaoDeTeste(Context).RegistrarVerificadoAsync(documento, conteudo.LongLength, hash);
        return DocumentoAPublicarMapping.ToDto(documento);
    }

    /// <summary>Grava o documento já confirmado, com a cópia gravada, como o banco o guarda depois da confirmação.</summary>
    public async Task<DocumentoAPublicar> GravarConfirmadoAsync()
    {
        DocumentoAPublicar documento = EnviosPendentesDeTeste.Documento(ProcessoId);
        new Unifesspa.UniPlus.Testes.Compartilhado.DocumentoAPublicarConfirmadoDeTeste(documento).Confirmar(1024, new string('a', 64), TimeProvider.System).IsSuccess.Should().BeTrue();
        Context.DocumentosAPublicar.Add(documento);
        await Context.SaveChangesAsync();
        return documento;
    }

    public Task<Result<ListarDocumentosAPublicarResult>> ListarAsync() =>
        ListarDocumentosAPublicarQueryHandler.Handle(
            new ListarDocumentosAPublicarQuery(ProcessoId, Finalidade: null, FaseId: null), Alcances, Documentos, CancellationToken.None);

    public Task<Result<AcessoDocumentoAPublicarDto>> AcessarAsync(Guid documentoId) =>
        ObterAcessoDocumentoAPublicarQueryHandler.Handle(
            new ObterAcessoDocumentoAPublicarQuery(ProcessoId, documentoId, FaseId: null),
            Alcances, Registro, Documentos, _storage, TimeProvider.System, CancellationToken.None);

    public ValueTask DisposeAsync() => Context.DisposeAsync();
}
