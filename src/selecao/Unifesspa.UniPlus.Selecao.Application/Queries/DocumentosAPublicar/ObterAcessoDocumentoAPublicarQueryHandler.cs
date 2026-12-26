namespace Unifesspa.UniPlus.Selecao.Application.Queries.DocumentosAPublicar;

using Unifesspa.UniPlus.Application.Abstractions.ArquivosEnviados;

using Unifesspa.UniPlus.Application.Abstractions.Storage;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using Wolverine.Attributes;

/// <summary>
/// Handler convention-based do acesso de leitura ao documento a publicar.
/// Assina só depois de estabelecer que o dono existe, que o documento existe, é deste processo,
/// está confirmado e, se for documento de ato, que a leitura ficou registrada — a assinatura é o último passo, nunca um que se
/// descarta depois. O dono é conferido antes do documento, e não deduzido dele: a porta lê pelo filtro global, então o
/// processo excluído logicamente não tem dono e é recusado como inexistente, mesmo com a linha e os documentos
/// preservados; o rascunho é apagado de dado com seus documentos. O que cada rota alcança é de
/// <see cref="AlcanceDosDocumentosAPublicar"/>.
/// </summary>
public static class ObterAcessoDocumentoAPublicarQueryHandler
{
    /// <summary>
    /// TTL da URL pre-assinada de leitura, em segundos. Bem menor que o do
    /// envio (<see cref="PrazosDoArquivoEnviado.EnvioSegundos"/>),
    /// e por um motivo concreto: o envio precisa cobrir a transferência de um
    /// arquivo de até 20 MB numa conexão ruim, enquanto a leitura só precisa
    /// cobrir o intervalo entre o clique e o navegador seguir o link.
    /// </summary>
    public const int TtlLeituraSegundos = PrazosDoArquivoEnviado.LeituraSegundos;

    /// <summary>TTL da URL pre-assinada de leitura como <see cref="TimeSpan"/> — ver <see cref="TtlLeituraSegundos"/>.</summary>
    public static readonly TimeSpan TtlLeitura = PrazosDoArquivoEnviado.Leitura;

    [NonTransactional]
    public static async Task<Result<AcessoDocumentoAPublicarDto>> Handle(
        ObterAcessoDocumentoAPublicarQuery query,
        AlcanceDosDocumentosAPublicar alcances,
        RegistroDaLeituraDoDocumentoDeAto registro,
        IDocumentoAPublicarRepository documentoAPublicarRepository,
        IArmazenamentoDosArquivosVerificados storage,
        TimeProvider clock,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(alcances);
        ArgumentNullException.ThrowIfNull(registro);
        ArgumentNullException.ThrowIfNull(documentoAPublicarRepository);
        ArgumentNullException.ThrowIfNull(storage);
        ArgumentNullException.ThrowIfNull(clock);
        AlcanceDaRota alcance = await alcances.DaRotaAsync(query.ProcessoSeletivoId, query.FaseId, cancellationToken).ConfigureAwait(false);
        Result<DocumentoAPublicar> confirmado = alcance.ProcessoExiste
            ? await ConfirmadoNoAlcanceAsync(query.DocumentoAPublicarId, alcance, documentoAPublicarRepository, cancellationToken).ConfigureAwait(false)
            : Result<DocumentoAPublicar>.Failure(AcessoAoProcesso.NaoEncontrado());
        return confirmado.IsFailure
            ? Result<AcessoDocumentoAPublicarDto>.Failure(confirmado.Error!)
            : await RegistrarEAssinarAsync(confirmado.Value!, query.FaseId, registro, storage, clock, cancellationToken).ConfigureAwait(false);
    }

    // O registro vem antes da assinatura: sem ele gravado, o endereço não é emitido.
    private static async Task<Result<AcessoDocumentoAPublicarDto>> RegistrarEAssinarAsync(
        DocumentoAPublicar confirmado, Guid? faseDaRota, RegistroDaLeituraDoDocumentoDeAto registro,
        IArmazenamentoDosArquivosVerificados storage, TimeProvider clock, CancellationToken cancellationToken)
    {
        Result registrada = await registro.RegistrarAsync(confirmado, faseDaRota, cancellationToken).ConfigureAwait(false);
        return registrada.IsFailure
            ? Result<AcessoDocumentoAPublicarDto>.Failure(registrada.Error!)
            : await AssinarLeituraAsync(confirmado, storage, clock, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Documento de outro processo, ou fora do alcance da rota, recebe a mesma recusa de documento inexistente: separar as duas confirmaria, a
    /// quem tenta um id colhido em outro lugar, que ele existe — e a rota deste processo não é o lugar de contar isso.
    /// O pendente não passou pela validação de conteúdo: o que está na chave de upload pode não ser do formato
    /// declarado, pode exceder o limite e pode ter sido sobrescrito enquanto a URL de PUT ainda valia.
    /// </summary>
    private static async Task<Result<DocumentoAPublicar>> ConfirmadoNoAlcanceAsync(
        Guid documentoId,
        AlcanceDaRota alcance,
        IDocumentoAPublicarRepository documentoAPublicarRepository,
        CancellationToken cancellationToken)
    {
        DocumentoAPublicar? documento = await documentoAPublicarRepository
            .ObterPorIdAsync(documentoId, cancellationToken)
            .ConfigureAwait(false);

        Result<DocumentoAPublicar> conferencia = alcance.Conferir(documento);
        if (conferencia.IsFailure) return conferencia;
        documento = conferencia.Value!;

        return documento.Situacao != StatusArquivoEnviado.Confirmado || documento.ObjectKeyConfirmado is null
            ? Result<DocumentoAPublicar>.Failure(new DomainError(
                DocumentoAPublicarErrorCodes.NaoConfirmado, MensagensDoDocumentoAPublicar.NaoConfirmado))
            : Result<DocumentoAPublicar>.Success(documento);
    }

    /// <summary>Emite o endereço temporário do arquivo, que já tem de estar confirmado. Não autoriza nem registra a leitura.</summary>
    internal static async Task<Result<AcessoDocumentoAPublicarDto>> AssinarLeituraAsync(
        DocumentoAPublicar confirmado,
        IArmazenamentoDosArquivosVerificados storage,
        TimeProvider clock,
        CancellationToken cancellationToken)
    {
        DateTimeOffset expiraEm = clock.GetUtcNow().Add(TtlLeitura);

        // A cópia gravada na confirmação, nunca a chave de upload: é ela que o hash do registro atesta, e a de upload segue alcançável
        // por uma URL de PUT que pode não ter expirado.
        string url = await storage
            .GerarUrlDeLeituraAsync(confirmado.ObjectKeyConfirmado!, confirmado.NomeArquivo, TtlLeitura, cancellationToken)
            .ConfigureAwait(false);

        return Result<AcessoDocumentoAPublicarDto>.Success(
            new AcessoDocumentoAPublicarDto(new Uri(url, UriKind.Absolute), expiraEm));
    }
}
