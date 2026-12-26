namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>As exigências de documento que a banca decide, escolhidas para conferir a consequência do descumprimento a ser aplicada.</summary>
internal static class ExigenciasDoLugarDaBanca
{
    /// <summary>As exigências da fase que não são de nenhuma etapa dela. Sem categoria atendida, a banca analisa todas.</summary>
    internal static IReadOnlyList<DocumentoExigido> DaFase(ExigenciasDeclaradas exigencias, Guid faseId, IReadOnlyList<string> categoriasAtendidas) =>
        [.. exigencias.DocumentosExigidos.Where(exigencia => exigencia.ExigidoNaFaseId == faseId && exigencia.ExigidoNaEtapaId is null
            && (categoriasAtendidas.Count == 0 || categoriasAtendidas.Contains(exigencia.TipoDocumentoCategoria)))];

    /// <summary>As exigências da etapa inteira, sejam quantas forem as bancas dela.</summary>
    internal static IReadOnlyList<DocumentoExigido> DaEtapa(ExigenciasDeclaradas exigencias, Guid etapaId) =>
        [.. exigencias.DocumentosExigidos.Where(exigencia => exigencia.ExigidoNaEtapaId == etapaId)];
}
