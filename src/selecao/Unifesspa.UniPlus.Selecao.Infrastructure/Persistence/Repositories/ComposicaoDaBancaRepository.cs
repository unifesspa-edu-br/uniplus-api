namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Authorization;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Cryptography;

internal sealed class ComposicaoDaBancaRepository(UniPlusDbContext contexto, IUniPlusEncryptionService cifra) : IComposicaoDaBancaRepository
{
    public async Task<IReadOnlyDictionary<Guid, string>> ObterNumerosDasPortariasAsync(Guid processoId, IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken) =>
        await contexto.Set<PortariaDeDesignacao>().AsNoTracking().Where(p => p.ProcessoSeletivoId == processoId && ids.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id, p => p.Numero, cancellationToken).ConfigureAwait(false);

    public void Adicionar(DesignacaoNaBanca designacao) => contexto.Set<DesignacaoNaBanca>().Add(designacao);

    public void AdicionarSubstituicao(SubstituicaoNaBanca substituicao) => contexto.Set<SubstituicaoNaBanca>().Add(substituicao);

    public async Task<TextoSensivelCifrado> CifrarMotivoAsync(TextoSensivel motivo, CancellationToken cancellationToken) =>
        TextoSensivelCifrado.Reidratar(await cifra.EncryptAsync(SelecaoEncryptionKeys.SensiveisAesGcm, motivo.ParaBytes(), cancellationToken).ConfigureAwait(false));

    public void Remover(DesignacaoNaBanca designacao) => contexto.Set<DesignacaoNaBanca>().Remove(designacao);

    public async Task<ComposicaoDaBanca?> ObterParaMutacaoAsync(
        Guid processoId, Guid faseId, Guid? etapaId, Guid bancaId, CancellationToken cancellationToken)
    {
        Result<VinculosDaBanca> vinculos = VinculosDaBanca.From(faseId, bancaId, etapaId);
        if (vinculos.IsFailure) { return null; }
        bool pertence = await contexto.Set<IdentidadeDaBanca>().AnyAsync(b => b.Id == bancaId && b.ProcessoSeletivoId == processoId, cancellationToken).ConfigureAwait(false)
            && await BancasNoLugar.Consultar(contexto, processoId, vinculos.Value!).AnyAsync(cancellationToken).ConfigureAwait(false);
        if (!pertence) { return null; }
        List<DesignacaoNaBanca> designacoes = await contexto.Set<DesignacaoNaBanca>().Where(d => d.BancaId == bancaId).OrderBy(d => d.CreatedAt).ThenBy(d => d.Id).ToListAsync(cancellationToken).ConfigureAwait(false);
        List<SubstituicaoNaBanca> substituicoes = await contexto.Set<SubstituicaoNaBanca>().Where(s => s.BancaId == bancaId).OrderBy(s => s.CreatedAt).ThenBy(s => s.Id).ToListAsync(cancellationToken).ConfigureAwait(false);
        return new ComposicaoDaBanca(bancaId, designacoes, substituicoes);
    }
}
