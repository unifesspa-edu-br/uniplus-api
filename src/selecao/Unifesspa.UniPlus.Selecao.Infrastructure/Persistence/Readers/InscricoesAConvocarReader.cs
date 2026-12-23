namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Readers;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Contracts;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;

internal sealed class InscricoesAConvocarReader(UniPlusDbContext context) : IInscricoesAConvocar
{
    public async Task<IReadOnlyDictionary<string, InscricaoAConvocar>> PorNumerosAsync(
        Guid processoSeletivoId, IReadOnlyCollection<string> numeros, CancellationToken cancellationToken = default)
    {
        // O caractere nulo não cabe em coluna de texto do Postgres e faria o parâmetro ser recusado: esse número não tem inscrição.
        string[] consultados = [.. numeros.Where(static numero => !numero.Contains('\0', StringComparison.Ordinal))];
        var enviadas = await context.Set<InscricaoRecord>()
            .AsNoTracking()
            .Where(i => i.ProcessoSeletivoId == processoSeletivoId && i.Situacao == SituacaoInscricao.Enviada)
            .Where(i => i.NumeroInscricao != null && consultados.Contains(i.NumeroInscricao))
            .Select(i => new { i.Id, Numero = i.NumeroInscricao!, i.OfertaCursoId, i.OfertaCursoSegundaOpcaoId, i.OfertaCursoListaDeEsperaId })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return enviadas.ToDictionary(
            static i => i.Numero,
            static i => new InscricaoAConvocar(i.Id, Escolhidas(i.OfertaCursoId, i.OfertaCursoSegundaOpcaoId, i.OfertaCursoListaDeEsperaId)),
            StringComparer.Ordinal);
    }

    private static HashSet<Guid> Escolhidas(params Guid?[] ofertas) => [.. ofertas.OfType<Guid>()];
}
