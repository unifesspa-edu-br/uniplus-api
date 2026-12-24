namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.OrdemDosCandidatos;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Ordena as pessoas candidatas de uma oferta pela nota final e, entre as empatadas, por cada critério de desempate do edital, na
/// ordem declarada.
/// </summary>
/// <remarks>
/// Cada critério divide os grupos ainda empatados, em vez de comparar pares: assim nem a ordem nem as faltas encontradas dependem
/// da ordem em que as pessoas chegam.
/// </remarks>
public static class OrdenacaoDosCandidatos
{
    /// <returns>A ordem, ou <see cref="OrdemImpedida"/> quando falta a uma pessoa empatada o dado que o critério compara.</returns>
    /// <exception cref="ArgumentException">A mesma inscrição, ou o mesmo número de inscrição, aparece mais de uma vez.</exception>
    /// <exception cref="InvalidOperationException">A versão publicada cita uma regra de desempate sem comparação.</exception>
    public static OrdemDaOferta Ordenar(IReadOnlyCollection<CandidatoNaOferta> candidatos, IReadOnlyList<CriterioDesempate> criterios)
    {
        ArgumentNullException.ThrowIfNull(candidatos);
        ArgumentNullException.ThrowIfNull(criterios);
        ExigirInscricoesDistintas(candidatos);

        List<DadoAusenteNoDesempate> faltas = [];
        IReadOnlyList<Grupo> grupos = [.. Dividir(candidatos, static candidato => candidato.NotaFinal).Select(static pessoas => new Grupo(pessoas, SeparadoPor: null))];
        foreach (ComparacaoDoDesempate comparacao in ComparacoesDoDesempate.De(criterios))
        {
            faltas.AddRange(FaltasEm(grupos, comparacao));
            grupos = [.. grupos.SelectMany(grupo => Desempatar(grupo, comparacao))];
        }

        return faltas.Count > 0 ? new OrdemImpedida(faltas) : new OrdemCalculada(Posicionar(grupos));
    }

    private static void ExigirInscricoesDistintas(IReadOnlyCollection<CandidatoNaOferta> candidatos)
    {
        if (candidatos.DistinctBy(static candidato => candidato.InscricaoId).Count() != candidatos.Count
            || candidatos.DistinctBy(static candidato => candidato.NumeroInscricao, StringComparer.Ordinal).Count() != candidatos.Count)
        {
            throw new ArgumentException("Cada inscrição aparece uma só vez na ordem da oferta.", nameof(candidatos));
        }
    }

    private static List<IReadOnlyList<CandidatoNaOferta>> Dividir(
        IEnumerable<CandidatoNaOferta> candidatos, Func<CandidatoNaOferta, decimal?> valor) =>
        [.. candidatos.GroupBy(valor).OrderByDescending(static grupo => grupo.Key).Select(static grupo => grupo.ToList())];

    private static IEnumerable<DadoAusenteNoDesempate> FaltasEm(
        IReadOnlyList<Grupo> grupos, ComparacaoDoDesempate comparacao) =>
        grupos.Where(static grupo => grupo.Pessoas.Count > 1)
            .SelectMany(static grupo => grupo.Pessoas)
            .Where(candidato => comparacao.Valor(candidato) is null)
            .OrderBy(static candidato => candidato.NumeroInscricao, StringComparer.Ordinal)
            .Select(candidato => new DadoAusenteNoDesempate(
                candidato.InscricaoId, comparacao.Criterio.Ordem, comparacao.Criterio.Regra, comparacao.AreaDoEnem));

    // Quem não tem o dado já saiu nas faltas; as demais pessoas do grupo seguem empatadas entre si, e as faltas delas também aparecem.
    // O primeiro dos grupos novos continua separado do grupo de cima pelo que já o separava; esta comparação só separa os seguintes.
    private static IEnumerable<Grupo> Desempatar(Grupo grupo, ComparacaoDoDesempate comparacao) =>
        grupo.Pessoas.Count == 1
            ? [grupo]
            : Dividir(grupo.Pessoas.Where(candidato => comparacao.Valor(candidato) is not null), comparacao.Valor)
                .Select((pessoas, indice) => new Grupo(pessoas, indice == 0 ? grupo.SeparadoPor : comparacao));

    private static List<PosicaoNaOrdem> Posicionar(IReadOnlyList<Grupo> grupos)
    {
        List<PosicaoNaOrdem> posicoes = [];
        int empates = 0;
        foreach (Grupo grupo in grupos)
        {
            int? empate = grupo.Pessoas.Count > 1 ? ++empates : null;
            CriterioQueDesempatou? desempate = grupo.SeparadoPor?.CriterioQueDesempatou();
            foreach (CandidatoNaOferta candidato in grupo.Pessoas.OrderBy(static candidato => candidato.NumeroInscricao, StringComparer.Ordinal))
            {
                posicoes.Add(new(posicoes.Count + 1, candidato.InscricaoId, empate, desempate));
                desempate = null;
            }
        }

        return posicoes;
    }

    /// <summary>Pessoas que nenhuma comparação feita até agora separou.</summary>
    /// <param name="SeparadoPor">A comparação que separou o grupo do anterior; nula no primeiro grupo e quando foi a nota.</param>
    private sealed record Grupo(IReadOnlyList<CandidatoNaOferta> Pessoas, ComparacaoDoDesempate? SeparadoPor);
}
