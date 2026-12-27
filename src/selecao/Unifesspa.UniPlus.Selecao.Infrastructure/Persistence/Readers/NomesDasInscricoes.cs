namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Readers;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

/// <summary>Lê os nomes de todas as inscrições pedidas, em grupos, pela mesma regra das listagens (<see cref="NomeDeExibicaoDaInscricao"/>).</summary>
internal sealed class NomesDasInscricoes(UniPlusDbContext dbContext, ValorGravadoDaResposta valorGravado) : INomesDasInscricoes
{
    internal const int InscricoesPorConsulta = 1000;

    public async Task<IReadOnlyList<NomeGravado>> LerGravadosAsync(IReadOnlyCollection<Guid> inscricaoIds, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(inscricaoIds);
        List<NomeGravado> lidos = [];
        foreach (Guid[] parte in inscricaoIds.Distinct().Chunk(InscricoesPorConsulta))
        {
            lidos.AddRange(await NomeDeExibicaoDaInscricao.LerGravadosAsync(dbContext.RespostasDaInscricao, parte, cancellationToken).ConfigureAwait(false));
        }

        return lidos;
    }

    public async Task<IReadOnlyDictionary<Guid, string>> DecifrarAsync(IReadOnlyList<NomeGravado> lidos, CancellationToken cancellationToken = default) =>
        await new NomeDeExibicaoDaInscricao(valorGravado).DecifrarAsync(lidos, cancellationToken).ConfigureAwait(false);
}
