namespace Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;

using Abstractions;

using Contracts;

using Kernel.Domain.ValueObjects;

/// <summary>Consulta o vínculo de quem ainda não foi convocado. Sem chamada publicada não há para quem guardar a resposta.</summary>
public sealed class ConsultaDoVinculoDasInscricoes(ICpfsDasInscricoes cpfs, ConsultaAoSistemaAcademico academico)
    : IConsultaDoVinculoDasInscricoes
{
    public async Task<IReadOnlyDictionary<Guid, SituacaoDoVinculoAtivo>> ConsultarAsync(
        Guid processoSeletivoId, IReadOnlyCollection<Guid> inscricaoIds, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(inscricaoIds);

        IReadOnlyDictionary<Guid, Cpf> daInscricao = await cpfs
            .LerAsync(processoSeletivoId, inscricaoIds, cancellationToken).ConfigureAwait(false);
        if (inscricaoIds.Any(id => !daInscricao.ContainsKey(id)))
        {
            throw new InvalidOperationException("Há inscrição sem o CPF no processo informado.");
        }

        IReadOnlyDictionary<Cpf, bool> respostas = await academico.ConsultarAsync(daInscricao.Values, cancellationToken).ConfigureAwait(false);
        return daInscricao.ToDictionary(static par => par.Key, par => Situacao(respostas, par.Value));
    }

    private static SituacaoDoVinculoAtivo Situacao(IReadOnlyDictionary<Cpf, bool> respostas, Cpf cpf) =>
        respostas.TryGetValue(cpf, out bool possui)
            ? possui ? SituacaoDoVinculoAtivo.ComVinculo : SituacaoDoVinculoAtivo.SemVinculo
            : SituacaoDoVinculoAtivo.Pendente;
}
