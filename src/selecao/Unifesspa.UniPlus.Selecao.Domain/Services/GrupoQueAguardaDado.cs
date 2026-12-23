namespace Unifesspa.UniPlus.Selecao.Domain.Services;

using Enums;

using ValueObjects;

/// <summary>
/// Decide se o grupo de quantidade mínima que espera um dado impede o envio, e por quais documentos. Não depende de quem
/// envia: o texto e o código da recusa são de quem chama.
/// </summary>
public static class GrupoQueAguardaDado
{
    /// <param name="grupo">
    /// Os documentos do grupo, de uma pessoa só quando ele se repete por pessoa, sem os que o grupo já atendido dispensa.
    /// </param>
    /// <param name="semDecisao">Os do grupo que esperam um dado que nenhuma outra causa explica.</param>
    /// <param name="foraDaContagem">As exigências cujas apresentações a contagem não confere, que não se pedem.</param>
    /// <returns>Nulo quando o grupo não impede o envio.</returns>
    public static ImpedimentoDoGrupo? Decidir(
        IReadOnlyList<DocumentoAvaliado> grupo, IReadOnlyList<DocumentoAvaliado> semDecisao, IReadOnlySet<Guid> foraDaContagem)
    {
        ArgumentNullException.ThrowIfNull(grupo);
        ArgumentNullException.ThrowIfNull(semDecisao);
        ArgumentNullException.ThrowIfNull(foraDaContagem);
        if (semDecisao.Count == 0)
        {
            return null;
        }

        IReadOnlyList<DocumentoAvaliado> semAnexo = ObrigatoriosSemAnexoQueImpedem(grupo, foraDaContagem);
        return semAnexo.Count > 0 || grupo.Any(EhObrigatorioSemDecisao) ? new(semAnexo, semDecisao) : null;
    }

    internal static bool EhObrigatorioSemDecisao(DocumentoAvaliado documento) =>
        documento is { Situacao: SituacaoDoDocumento.PodeSerExigido, Documento.Obrigatorio: true };

    // A escolha do que o obrigatório sem anexo faz fica só aqui: ele impede o envio sempre que o grupo espera um dado e
    // ainda não chegou à quantidade mínima.
    private static IReadOnlyList<DocumentoAvaliado> ObrigatoriosSemAnexoQueImpedem(
        IReadOnlyList<DocumentoAvaliado> grupo, IReadOnlySet<Guid> foraDaContagem) =>
        [.. grupo.Where(d => d is { Situacao: SituacaoDoDocumento.Pendente, Documento.Obrigatorio: true }
            && !foraDaContagem.Contains(d.Documento.Id))];
}

/// <summary>O que impede o envio no grupo: os obrigatórios sem anexo e os documentos que esperam um dado.</summary>
public sealed record ImpedimentoDoGrupo(
    IReadOnlyList<DocumentoAvaliado> ObrigatoriosSemAnexo, IReadOnlyList<DocumentoAvaliado> SemDecisao);
