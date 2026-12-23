namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Domain.Entities;
using Domain.Enums;
using Domain.Errors;
using Domain.ValueObjects;

using Kernel.Results;

/// <summary>
/// Localiza a exigência e o grupo que determina sua repetição na versão da inscrição.
/// </summary>
public static class ExigenciaDaInscricao
{
    public sealed record Localizada(DocumentoExigido Exigencia, string? GrupoRepetido);

    public static Localizada? Localizar(RegrasDeComprovacaoDaVersao regras, Guid exigenciaId)
    {
        ArgumentNullException.ThrowIfNull(regras);

        foreach (RegraDeComprovacao regra in regras.RegrasSemGrupo)
        {
            if (Localizar(regra, exigenciaId, null) is { } encontrada)
            {
                return encontrada;
            }
        }

        return null;
    }

    /// <summary>
    /// A exigência que se repete pede uma das ocorrências que há no grupo, entre os grupos recebidos; a
    /// que não se repete não admite ocorrência.
    /// </summary>
    public static DomainError? RecusaDaOcorrencia(
        IReadOnlyDictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> grupos, string? grupoRepetido, string? ocorrenciaId)
    {
        ArgumentNullException.ThrowIfNull(grupos);
        bool valida = grupoRepetido is null
            ? string.IsNullOrWhiteSpace(ocorrenciaId)
            : grupos.TryGetValue(grupoRepetido, out IReadOnlyList<OcorrenciaDeGrupoInscricao>? ocorrencias)
                && ocorrencias.Any(o => string.Equals(o.Id, ocorrenciaId, StringComparison.Ordinal));
        return valida
            ? null
            : new DomainError(
                DocumentoDaInscricaoErrorCodes.OcorrenciaInvalida,
                grupoRepetido is null
                    ? "Esta exigência não se repete: não informe a ocorrência."
                    : "Esta exigência vale por ocorrência: informe uma ocorrência que a inscrição tenha.");
    }

    private static Localizada? Localizar(RegraDeComprovacao regra, Guid exigenciaId, string? grupoRepetido)
    {
        string? repetido = regra.GrupoDoFormularioParaRepeticao ?? grupoRepetido;
        if (regra.Forma == FormaDeComprovacao.Documento)
        {
            return regra.DocumentoExigido is { } documento && documento.Id == exigenciaId ? new Localizada(documento, repetido) : null;
        }

        return LocalizarNosItens(regra.Itens, exigenciaId, repetido);
    }

    private static Localizada? LocalizarNosItens(IEnumerable<RegraDeComprovacao> itens, Guid exigenciaId, string? repetido)
    {
        foreach (RegraDeComprovacao item in itens)
        {
            if (Localizar(item, exigenciaId, repetido) is { } encontrada)
            {
                return encontrada;
            }
        }

        return null;
    }
}
