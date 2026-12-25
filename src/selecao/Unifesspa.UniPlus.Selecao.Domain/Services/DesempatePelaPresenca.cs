namespace Unifesspa.UniPlus.Selecao.Domain.Services;

using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>
/// Entre linhas do retorno do INEP com notas iguais, fica com a que registra a pessoa presente, área por área, na ordem de
/// <see cref="AreaDoEnem.Todas"/> (ADR-0149).
/// </summary>
internal static class DesempatePelaPresenca
{
    /// <returns>Qualquer uma das que ainda empatam: elas são iguais em notas e em presença e dão o mesmo registro.</returns>
    internal static LinhaDoConflito Escolher(IReadOnlyList<LinhaDoConflito> comNotasIguais) =>
        AreaDoEnem.Todas.Aggregate(comNotasIguais, Restringir)[0];

    private static IReadOnlyList<LinhaDoConflito> Restringir(IReadOnlyList<LinhaDoConflito> linhas, string area)
    {
        LinhaDoConflito[] presentes = [.. linhas.Where(linha =>
            linha.Notas.Any(nota => nota.AreaCodigo == area && nota.Situacao == SituacaoDaProvaNoEnem.Presente))];
        return presentes.Length > 0 ? presentes : linhas;
    }
}
