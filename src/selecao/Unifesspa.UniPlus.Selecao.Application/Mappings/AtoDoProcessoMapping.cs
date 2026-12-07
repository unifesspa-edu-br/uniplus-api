namespace Unifesspa.UniPlus.Selecao.Application.Mappings;

using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Projeção <c>AtoDoProcesso</c> → <c>AtoDoProcessoDto</c>.</summary>
public static class AtoDoProcessoMapping
{
    /// <exception cref="InvalidOperationException">Documento referenciado pelo ato ausente.</exception>
    public static AtoDoProcessoDto ToDto(AtoDoProcesso ato, IReadOnlyDictionary<Guid, DocumentoAPublicar> documentos)
    {
        ArgumentNullException.ThrowIfNull(ato);
        ArgumentNullException.ThrowIfNull(documentos);

        return DadosDoAto(ato, documentos);
    }

    internal static AtoDoProcessoDto ComMarcas(AtoDoProcessoDto ato, AtoDivulgado? divulgado) => ato with
    {
        CorrigidaPor = MarcasDaPublicacaoMapping.Correcao(divulgado?.CorrigidaPor),
        SubstituidaPor = MarcasDaPublicacaoMapping.Substituicao(divulgado?.SubstituidaPor),
    };

    private static AtoDoProcessoDto DadosDoAto(AtoDoProcesso ato, IReadOnlyDictionary<Guid, DocumentoAPublicar> documentos) =>
        new(ato.Id, ato.TipoCodigo, ato.TipoNome, ato.Numero, ato.DataDoAto, ato.PublicadoEm, ato.Assinante,
            ato.AtoCorrigidoId, ato.MotivoDaCorrecao, ato.CicloDoItem, ato.PublicacaoSubstituidaId,
            ato.PoliticaDeDivulgacaoConfirmadaEm is not null,
            Documento(ato.Id, documentos, ato.DocumentoPrincipalId, nomeDeExibicao: null), Anexos(ato, documentos));

    private static List<DocumentoDoAtoDto> Anexos(AtoDoProcesso ato, IReadOnlyDictionary<Guid, DocumentoAPublicar> documentos) =>
        [.. ato.Anexos
            .OrderBy(static a => a.Ordem)
            .Select(a => Documento(ato.Id, documentos, a.DocumentoAPublicarId, a.NomeDeExibicao))];

    // O registro referencia o documento por chave estrangeira: a ausência não é um caso da consulta,
    // é dado inconsistente, e esconder o documento faria o ato parecer publicado sem ele.
    private static DocumentoDoAtoDto Documento(
        Guid atoId,
        IReadOnlyDictionary<Guid, DocumentoAPublicar> documentos,
        Guid documentoId,
        string? nomeDeExibicao) =>
        documentos.TryGetValue(documentoId, out DocumentoAPublicar? documento)
            ? Documento(documento, nomeDeExibicao)
            : throw new InvalidOperationException(
                $"O ato {atoId} referencia o documento {documentoId}, que não existe no processo.");

    private static DocumentoDoAtoDto Documento(DocumentoAPublicar documento, string? nomeDeExibicao) =>
        new(documento.Id, documento.NomeArquivo, nomeDeExibicao, documento.TipoDeMidia, documento.HashSha256);
}
