namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Readers;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

// As inscrições são restringidas ao processo antes de qualquer decifragem.
internal sealed class CpfsDasInscricoesReader(UniPlusDbContext contexto, ValorGravadoDaResposta valores) : ICpfsDasInscricoes
{
    public async Task<IReadOnlyDictionary<Guid, Cpf>> LerAsync(
        Guid processoSeletivoId, IReadOnlyCollection<Guid> inscricaoIds, CancellationToken cancellationToken)
    {
        IQueryable<Guid> doProcesso = contexto.Set<InscricaoRecord>()
            .Where(inscricao => inscricao.ProcessoSeletivoId == processoSeletivoId && inscricaoIds.Contains(inscricao.Id))
            .Select(inscricao => inscricao.Id);
        Dictionary<Guid, string> cpfs = await CpfDaInscricao
            .LerAsync(
                contexto.RespostasDaInscricao.Where(resposta => doProcesso.Contains(resposta.InscricaoId)), valores, cancellationToken)
            .ConfigureAwait(false);

        return cpfs.ToDictionary(static cpf => cpf.Key, static cpf => CpfDaInscricao.Revalidar(cpf.Value));
    }
}
