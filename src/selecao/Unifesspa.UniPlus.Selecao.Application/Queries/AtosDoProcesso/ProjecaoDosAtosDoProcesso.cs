namespace Unifesspa.UniPlus.Selecao.Application.Queries.AtosDoProcesso;

using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Mappings;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Projeta registros de atos do processo no DTO da consulta administrativa, buscando só os documentos que os
/// atos referenciam. É o que a lista e a consulta de um ato têm em comum.
/// </summary>
internal static class ProjecaoDosAtosDoProcesso
{
    /// <remarks>A ordem do resultado é a de <paramref name="atos"/>.</remarks>
    internal static async Task<AtoDoProcessoDto[]> ProjetarAsync(
        Guid processoSeletivoId,
        IReadOnlyList<AtoDoProcesso> atos,
        IDocumentoAPublicarRepository documentoAPublicarRepository,
        ICertameDivulgadoRepository certameDivulgadoRepository,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<DocumentoAPublicar> documentos = await documentoAPublicarRepository
            .ListarDoProcessoAsync(processoSeletivoId, IdsDosDocumentosDe(atos), cancellationToken)
            .ConfigureAwait(false);

        Dictionary<Guid, DocumentoAPublicar> documentosPorId = documentos.ToDictionary(static d => d.Id);

        CertameDivulgado? divulgado = await certameDivulgadoRepository.ObterParaLeituraAsync(processoSeletivoId, cancellationToken).ConfigureAwait(false);
        Dictionary<Guid, AtoDivulgado> divulgados = IndexarDivulgados(divulgado);
        return [.. atos.Select(a => Projetar(a, documentosPorId, divulgados))];
    }

    /// <summary>Os documentos que os atos referenciam. O histórico de envios do processo inclui outros, que nenhum ato usou.</summary>
    internal static Guid[] IdsDosDocumentosDe(IEnumerable<AtoDoProcesso> atos) =>
        [.. atos.SelectMany(static a => a.Anexos.Select(static x => x.DocumentoAPublicarId).Append(a.DocumentoPrincipalId)).Distinct()];

    internal static Dictionary<Guid, AtoDivulgado> IndexarDivulgados(CertameDivulgado? divulgado) =>
        (divulgado?.AtosDivulgados ?? []).ToDictionary(static a => a.AtoId);

    internal static AtoDoProcessoDto Projetar(AtoDoProcesso ato, IReadOnlyDictionary<Guid, DocumentoAPublicar> documentos,
        IReadOnlyDictionary<Guid, AtoDivulgado> divulgados) =>
        AtoDoProcessoMapping.ComCorrecaoESubstituicao(AtoDoProcessoMapping.ToDto(ato, documentos), divulgados.GetValueOrDefault(ato.Id));

    internal static async Task<AtoDoProcessoDto> ProjetarUmAsync(
        Guid processoSeletivoId,
        AtoDoProcesso ato,
        IDocumentoAPublicarRepository documentoAPublicarRepository,
        ICertameDivulgadoRepository certameDivulgadoRepository,
        CancellationToken cancellationToken) =>
        (await ProjetarAsync(processoSeletivoId, [ato], documentoAPublicarRepository, certameDivulgadoRepository, cancellationToken).ConfigureAwait(false))[0];
}
