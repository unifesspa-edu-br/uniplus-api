namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>
/// Leva a julgamento cada decisão que o recurso contesta e que ainda não está em nenhum, sem confirmar a transação. Repetir a
/// abertura não muda nada: a decisão já reunida a um julgamento não é mais lida como pendente.
/// </summary>
public sealed class AberturaDoJulgamento(IJulgamentosDeRecurso julgamentos, TimeProvider relogio)
{
    /// <returns>Os julgamentos em curso que receberam as decisões deste recurso, abertos agora ou antes.</returns>
    public async Task<IReadOnlyList<JulgamentoDeRecurso>> AbrirAsync(Guid processoSeletivoId, Guid recursoId, CancellationToken cancellationToken)
    {
        DateTimeOffset instante = relogio.GetUtcNow();
        IReadOnlyList<DecisaoContestadaNoRecurso> semJulgamento = await julgamentos
            .ListarDecisoesSemJulgamentoAsync(processoSeletivoId, recursoId, cancellationToken).ConfigureAwait(false);
        List<JulgamentoDeRecurso> emCurso = [];
        foreach (DecisaoContestadaNoRecurso recorrida in semJulgamento)
        {
            emCurso.Add(await LevarAJulgamentoAsync(recorrida, instante, cancellationToken).ConfigureAwait(false));
        }

        return emCurso;
    }

    private async Task<JulgamentoDeRecurso> LevarAJulgamentoAsync(
        DecisaoContestadaNoRecurso recorrida, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        JulgamentoDeRecurso? ultimo = await julgamentos
            .ObterUltimoSemResultadoAsync(recorrida.ProcessoSeletivoId, recorrida.InscricaoId, recorrida.Decisao, cancellationToken).ConfigureAwait(false);
        if (ultimo is { Decisao: null })
        {
            ultimo.Receber(recorrida);
            await julgamentos.PrepararGravacaoAsync(ultimo, cancellationToken).ConfigureAwait(false);
            return ultimo;
        }

        JulgamentoDeRecurso novo = ultimo?.AbrirSeguinte(instante)
            ?? JulgamentoDeRecurso.Abrir(recorrida.ProcessoSeletivoId, recorrida.InscricaoId, recorrida.Decisao, instante);
        novo.Receber(recorrida);
        await julgamentos.AdicionarAsync(novo, cancellationToken).ConfigureAwait(false);
        return novo;
    }
}
