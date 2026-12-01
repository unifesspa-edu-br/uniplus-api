namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;

/// <summary>
/// A regra única do nome que a Seleção exibe de uma inscrição a quem a opera (ADR-0082): o nome social, quando
/// preenchido, vale no lugar do civil; o texto sai sem espaços nas pontas; a inscrição sem nome algum fica sem nome.
/// Lê só as respostas de texto do nome, que não são cifradas, sem hidratar a inscrição.
/// </summary>
/// <remarks>
/// Conta apenas a resposta <b>informada</b> pelo candidato, na ocorrência raiz. O nome exibido é o que a pessoa declarou, e
/// uma resposta derivada pelo sistema com o mesmo código de dado nunca deve se sobrepor a ela; nenhum dos dois dados é
/// derivado hoje, então o filtro só fixa a invariante, no lugar de deixar cada leitor decidir.
/// </remarks>
internal static class NomeDeExibicaoDaInscricao
{
    private static readonly string[] Dados = [ConjuntoBasicoDaInscricao.Nome, ConjuntoBasicoDaInscricao.NomeSocial];

    /// <summary>O nome de exibição de cada inscrição de <paramref name="ids"/> que tem nome; as demais não aparecem.</summary>
    public static async Task<Dictionary<Guid, string>> LerAsync(
        IQueryable<RespostaDaInscricaoRecord> respostas, Guid[] ids, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(respostas);
        ArgumentNullException.ThrowIfNull(ids);

        List<NomeDaInscricao> linhas = await ConsultarNomesAsync(respostas, ids, cancellationToken).ConfigureAwait(false);
        return NomesDasInscricoes(linhas);
    }

    private static async Task<List<NomeDaInscricao>> ConsultarNomesAsync(
        IQueryable<RespostaDaInscricaoRecord> respostas, Guid[] ids, CancellationToken cancellationToken) =>
        await respostas.AsNoTracking()
            .Where(r => ids.Contains(r.InscricaoId)
                && r.OcorrenciaId == null && r.RecursoId == null
                && r.Origem == OrigemDaResposta.Informada
                && r.ValorTexto != null && Dados.Contains(r.DadoCodigo))
            .Select(static r => new NomeDaInscricao(r.InscricaoId, r.DadoCodigo, r.ValorTexto!))
            .ToListAsync(cancellationToken).ConfigureAwait(false);

    private static Dictionary<Guid, string> NomesDasInscricoes(IEnumerable<NomeDaInscricao> linhas)
    {
        Dictionary<Guid, string> nomes = [];
        foreach (IGrouping<Guid, NomeDaInscricao> porInscricao in linhas.GroupBy(static l => l.InscricaoId))
        {
            string? social = TextoDe(porInscricao.Where(static l => l.DadoCodigo == ConjuntoBasicoDaInscricao.NomeSocial).Select(static l => l.Texto));
            string? civil = TextoDe(porInscricao.Where(static l => l.DadoCodigo == ConjuntoBasicoDaInscricao.Nome).Select(static l => l.Texto));
            if ((social ?? civil) is { } nome)
            {
                nomes[porInscricao.Key] = nome;
            }
        }

        return nomes;
    }

    private sealed record NomeDaInscricao(Guid InscricaoId, string DadoCodigo, string Texto);

    private static string? TextoDe(IEnumerable<string> textos) =>
        textos.Select(static t => t.Trim()).FirstOrDefault(static t => t.Length > 0);
}
