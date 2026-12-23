namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;

/// <summary>
/// Lê e guarda as respostas sobre o vínculo em <c>selecao.consultas_de_vinculo</c>. A gravação é uma só instrução, que se
/// confirma sozinha e não toca a resposta que já existe; depois dela se lê o que ficou.
/// </summary>
public sealed class ConsultasDeVinculoRepository(UniPlusDbContext contexto) : IConsultasDeVinculoRepository
{
    public async Task<IReadOnlyDictionary<Guid, VinculoVerificado>> ObterAsync(
        ChamadaDaVerificacao chamada, IReadOnlyCollection<Guid> inscricoes, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(chamada);
        ArgumentNullException.ThrowIfNull(inscricoes);

        return await contexto.Set<ConsultaDeVinculoRecord>().AsNoTracking()
            .Where(c => c.FaseChave == chamada.FaseChave && c.NumeroDaChamada == chamada.Numero && inscricoes.Contains(c.InscricaoId))
            .ToDictionaryAsync(static c => c.InscricaoId, static c => new VinculoVerificado(c.PossuiVinculo, c.ConsultadaEm), cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<IReadOnlyDictionary<Guid, VinculoVerificado>> GuardarAsync(
        ChamadaDaVerificacao chamada, IReadOnlyDictionary<Guid, bool> possuiVinculo, DateTimeOffset consultadaEm,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(chamada);
        ArgumentNullException.ThrowIfNull(possuiVinculo);

        Guid[] inscricoes = [.. possuiVinculo.Keys];
        bool[] possui = [.. inscricoes.Select(i => possuiVinculo[i])];
        // Em ordem: dois pedidos com as mesmas pessoas esperam um pelo outro, sem se bloquear mutuamente.
        await contexto.Database.ExecuteSqlAsync($"""
            INSERT INTO selecao.consultas_de_vinculo (inscricao_id, fase_chave, numero_da_chamada, possui_vinculo, consultada_em)
            SELECT p.inscricao_id, {chamada.FaseChave}, {chamada.Numero}, p.possui_vinculo, {consultadaEm}
            FROM unnest({inscricoes}, {possui}) AS p (inscricao_id, possui_vinculo)
            ORDER BY p.inscricao_id
            ON CONFLICT (inscricao_id, fase_chave, numero_da_chamada) DO NOTHING
            """, cancellationToken).ConfigureAwait(false);
        return await ObterAsync(chamada, inscricoes, cancellationToken).ConfigureAwait(false);
    }
}
