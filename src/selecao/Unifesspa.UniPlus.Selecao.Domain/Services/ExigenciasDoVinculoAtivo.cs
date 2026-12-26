namespace Unifesspa.UniPlus.Selecao.Domain.Services;

using Entities;

using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;

/// <summary>
/// As exigências de documento cuja condição cita o vínculo ativo de graduação da pessoa na Unifesspa. A pessoa não responde esse
/// dado: ele vem da consulta à API acadêmica, que só é feita quando a versão do edital o cita.
/// </summary>
public static class ExigenciasDoVinculoAtivo
{
    /// <summary>O código do dado no catálogo de dados do candidato.</summary>
    public const string CodigoDoDado = "VINCULO_ATIVO_GRADUACAO_UNIFESSPA";

    /// <summary>Dos formulários dados, os que têm exigência que cita o vínculo, na ordem em que vieram.</summary>
    /// <param name="exigencias">As exigências da versão do edital fixada na convocação.</param>
    /// <param name="formularios">Os formulários que a convocação pede.</param>
    public static IReadOnlyList<CodigoDoFormulario> FormulariosQueCitam(
        IEnumerable<DocumentoExigido> exigencias, IEnumerable<CodigoDoFormulario> formularios)
    {
        ArgumentNullException.ThrowIfNull(exigencias);
        ArgumentNullException.ThrowIfNull(formularios);

        HashSet<CodigoDoFormulario> queCitam = [.. exigencias.Where(Cita).Select(static e => e.FormularioCodigo)];
        return [.. formularios.Where(queCitam.Contains)];
    }

    /// <summary>Se alguma condição da exigência cita o vínculo.</summary>
    internal static bool Cita(DocumentoExigido exigencia) =>
        exigencia.Condicoes.Any(static c => string.Equals(c.Dado, CodigoDoDado, StringComparison.Ordinal));

    /// <summary>Devolve os dados disponíveis para avaliar a exigência.</summary>
    internal static IReadOnlyDictionary<string, DadoResolvido> DadosDaExigencia(
        Guid exigenciaId, IReadOnlyDictionary<string, DadoResolvido> dados, IReadOnlySet<Guid> exigenciasSemVinculo) =>
        exigenciasSemVinculo.Contains(exigenciaId)
            ? dados.Where(static par => par.Key != CodigoDoDado).ToDictionary(static par => par.Key, static par => par.Value, StringComparer.Ordinal)
            : dados;
}
