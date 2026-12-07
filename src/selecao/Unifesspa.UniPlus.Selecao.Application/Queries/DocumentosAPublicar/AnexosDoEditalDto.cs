namespace Unifesspa.UniPlus.Selecao.Application.Queries.DocumentosAPublicar;

using Domain.Entities;
using Domain.Enums;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;

public sealed record AnexoDoEditalDto(Guid DocumentoId, string Nome, int Ordem, string NomeArquivo,
    CodigoComRotulo<FormatoDeDocumento> Formato, CodigoComRotulo<StatusArquivoEnviado> Situacao);

public sealed record AnexosDoEditalResult(IReadOnlyList<AnexoDoEditalDto> Items)
{
    public static AnexosDoEditalResult DosDocumentos(IReadOnlyList<DocumentoAPublicar> documentos) => new(
        [.. documentos.Select((documento, indice) => new AnexoDoEditalDto(
            documento.Id, documento.NomeNoEdital, indice + 1,
            documento.NomeArquivo, CodigoComRotulo<FormatoDeDocumento>.De(documento.Formato),
            CodigoComRotulo<StatusArquivoEnviado>.De(documento.Situacao)))]);
}
