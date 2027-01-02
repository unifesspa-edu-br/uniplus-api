namespace Unifesspa.UniPlus.Selecao.Application.Commands.AtosDoProcesso;

using Domain.Entities;
using Domain.Enums;
using Domain.Errors;
using Domain.Interfaces;
using Domain.ProcessosSeletivos.Assinantes;

using Unifesspa.UniPlus.Kernel.Results;

/// <summary>Confere os arquivos de um documento do resultado já aceito e os separa em anexos do ato.</summary>
public sealed class ConferenciaDosArquivosDoResultado(IDocumentoAPublicarRepository arquivos)
{
    private static readonly DomainError Apagado = new(
        PublicacaoDoResultadoErrorCodes.ArquivoApagado, "Um arquivo do documento do resultado não está mais disponível.");

    internal async Task<DomainError?> RecusaPorArquivoApagadoAsync(DocumentoDoResultado documento, CancellationToken cancellationToken)
    {
        IReadOnlyList<DocumentoAPublicar> registros = await arquivos.ListarDoProcessoAsync(
            documento.ProcessoSeletivoId, Ids(documento), cancellationToken).ConfigureAwait(false);
        return Disponiveis(documento, registros) ? null : Apagado;
    }

    internal async Task<ListaDoResultadoConferida> ComOsArquivosAsync(
        DocumentoDoResultado documento, IReadOnlyList<ArquivoAssinadoDoAto>? pares, CancellationToken cancellationToken)
    {
        Guid[] ids = Ids(documento);
        IReadOnlyList<DocumentoAPublicar> registros = await arquivos
            .ListarDoProcessoAsync(documento.ProcessoSeletivoId, ids, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<DocumentoAPublicar> assinados = await arquivos
            .ListarAssinadosDosArquivosAsync(documento.ProcessoSeletivoId, ids, cancellationToken).ConfigureAwait(false);
        (IReadOnlyList<FieldError> recusas, IReadOnlyDictionary<Guid, DocumentoAPublicar> aceitos) =
            ConferenciaDosArquivosAssinados.Conferir(documento, pares, assinados);
        return Disponiveis(documento, registros)
            ? MontarLista(documento, registros, recusas, aceitos)
            : ListaDoResultadoConferida.Recusada(new FieldError(ConferenciaDaListaDoResultado.Campo, Apagado));
    }

    private static Guid[] Ids(DocumentoDoResultado documento) => [.. documento.Arquivos.Select(static a => a.DocumentoAPublicarId)];

    private static bool Disponiveis(DocumentoDoResultado documento, IReadOnlyList<DocumentoAPublicar> registros) =>
        documento.Arquivos.All(a => registros.Any(r => r.Id == a.DocumentoAPublicarId && r.Situacao == StatusArquivoEnviado.Confirmado));

    private static ListaDoResultadoConferida MontarLista(DocumentoDoResultado documento, IReadOnlyList<DocumentoAPublicar> registros,
        IReadOnlyList<FieldError> recusas, IReadOnlyDictionary<Guid, DocumentoAPublicar> aceitos)
    {
        ArquivoDoResultado[] partes = [.. documento.Arquivos.Where(static a => a.Formato == FormatoDeDocumento.Pdf)];
        AnexoConferido[] anexos = [.. partes.Where(a => aceitos.ContainsKey(a.Id))
            .Select(a => new AnexoConferido(aceitos[a.Id], registros.Single(r => r.Id == a.DocumentoAPublicarId).NomeArquivo)),
            .. documento.Arquivos.Where(static a => a.Formato == FormatoDeDocumento.Ods)
                .Select(a => registros.Single(r => r.Id == a.DocumentoAPublicarId)).Select(static r => new AnexoConferido(r, r.NomeArquivo))];
        string[] nomes = [.. documento.Arquivos.Select(a => registros.Single(r => r.Id == a.DocumentoAPublicarId).NomeArquivo)];
        return new(recusas, anexos, AssinantesDaEmissao.NomesNoAto(documento.AssinantesAptos())) { NomesGerados = nomes };
    }
}
