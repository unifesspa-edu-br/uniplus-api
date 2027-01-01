namespace Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas;

using Unifesspa.UniPlus.Selecao.Application.Commands.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>
/// Os bloqueios de quem agenda, altera, inclui participantes ou registra presença, sempre na mesma ordem, para que dois pedidos nunca
/// esperem um pelo outro: a banca, as sessões e as avaliações, cada grupo na ordem do identificador. O instante do ato e toda leitura
/// que decide vêm depois do último.
/// </summary>
/// <remarks>
/// A banca, compartilhada, segura a retificação que a retira, e o processo não é bloqueado (ADR-0170, emenda 7). A sessão decide a disputa
/// entre quem a altera e quem põe ou tira pessoas dela; a avaliação, a disputa pela mesma pessoa. As sessões de origem são as das
/// participações que o pedido cita: a participação não muda de sessão, e a que deixou de valer é recusada na conferência.
/// <para>Quem altera a sessão ou registra presença bloqueia também as avaliações de quem está nela, porque o voto e o parecer, que não
/// convivem com a falta, bloqueiam a avaliação e não a sessão.</para>
/// </remarks>
public sealed class TravasDaAgenda(IProcessoSeletivoRepository processos, IComposicaoDaBancaRepository composicoes,
    IAgendaDasBancasRepository agenda, IAvaliacoesDaConvocacaoRepository avaliacoes)
{
    /// <summary>
    /// Os bloqueios de quem registra presença ou falta: o processo, a banca, a sessão e as avaliações dela. Só aqui o processo é bloqueado,
    /// compartilhado e antes da banca, porque o registro depende de o resultado não estar publicado, e quem publica bloqueia o processo.
    /// </summary>
    internal Task TomarParaRegistrarPresencasAsync(SessaoAAlterar sessao, CancellationToken cancellationToken) =>
        TomarParaRegistrarPresencasAsync(sessao.ProcessoSeletivoId, sessao.Acesso.Ato.Vinculos.BancaId, [sessao.SessaoId], cancellationToken);

    internal async Task TomarParaRegistrarPresencasAsync(
        Guid processoId, Guid bancaId, IReadOnlyCollection<Guid> sessoes, CancellationToken cancellationToken)
    {
        await processos.TravarParaLeituraAsync(processoId, cancellationToken).ConfigureAwait(false);
        await composicoes.TravarParaDecidirAsync(processoId, bancaId, cancellationToken).ConfigureAwait(false);
        await TravarSessoesComAvaliacoesAsync(sessoes, bancaId, cancellationToken).ConfigureAwait(false);
    }

    internal async Task TomarParaAlterarAsync(SessaoAAlterar sessao, CancellationToken cancellationToken)
    {
        Guid bancaId = sessao.Acesso.Ato.Vinculos.BancaId;
        await composicoes.TravarParaDecidirAsync(sessao.ProcessoSeletivoId, bancaId, cancellationToken).ConfigureAwait(false);
        await TravarSessoesComAvaliacoesAsync([sessao.SessaoId], bancaId, cancellationToken).ConfigureAwait(false);
    }

    internal Task TomarAsync(BancaNaChamada banca, IReadOnlyList<ParticipantePedido> participantes, CancellationToken cancellationToken) =>
        TomarAsync(banca.ProcessoSeletivoId, banca.BancaId, [], participantes, cancellationToken);

    internal Task TomarAsync(SessaoAAlterar sessao, IReadOnlyList<ParticipantePedido> participantes, CancellationToken cancellationToken) =>
        TomarAsync(sessao.ProcessoSeletivoId, sessao.Acesso.Ato.Vinculos.BancaId, [sessao.SessaoId], participantes, cancellationToken);

    private async Task TomarAsync(Guid processoId, Guid bancaId, IReadOnlyList<Guid> sessoesDoPedido,
        IReadOnlyList<ParticipantePedido> participantes, CancellationToken cancellationToken)
    {
        await composicoes.TravarParaDecidirAsync(processoId, bancaId, cancellationToken).ConfigureAwait(false);
        Guid[] sessoes = [.. sessoesDoPedido.Union(await SessoesDeOrigemAsync(participantes, bancaId, cancellationToken).ConfigureAwait(false))];
        if (sessoes.Length > 0) await agenda.TravarSessoesAsync(sessoes, bancaId, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<Guid> cadastros = await AvaliacoesAsync(participantes, bancaId, cancellationToken).ConfigureAwait(false);
        if (cadastros.Count > 0) await avaliacoes.TravarAsync(cadastros, bancaId, cancellationToken).ConfigureAwait(false);
    }

    private async Task TravarSessoesComAvaliacoesAsync(IReadOnlyCollection<Guid> sessoes, Guid bancaId, CancellationToken cancellationToken)
    {
        await agenda.TravarSessoesAsync(sessoes, bancaId, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<Guid> cadastros = await agenda.ListarAvaliacoesDaSessaoAsync(sessoes, cancellationToken).ConfigureAwait(false);
        if (cadastros.Count > 0) await avaliacoes.TravarAsync(cadastros, bancaId, cancellationToken).ConfigureAwait(false);
    }

    private async Task<IReadOnlyList<Guid>> SessoesDeOrigemAsync(
        IReadOnlyList<ParticipantePedido> participantes, Guid bancaId, CancellationToken cancellationToken)
    {
        Guid[] citadas = [.. participantes.Select(static participante => participante.ParticipacaoAnteriorId).OfType<Guid>().Distinct()];
        return citadas.Length == 0 ? [] : await agenda.ListarSessoesDasParticipacoesAsync(citadas, bancaId, cancellationToken).ConfigureAwait(false);
    }

    private async Task<IReadOnlyList<Guid>> AvaliacoesAsync(
        IReadOnlyList<ParticipantePedido> participantes, Guid bancaId, CancellationToken cancellationToken)
    {
        Guid[] convocacoes = [.. participantes.Select(static participante => participante.ConvocacaoId).Distinct()];
        return convocacoes.Length == 0 ? [] : await agenda.ListarAvaliacoesAsync(convocacoes, bancaId, cancellationToken).ConfigureAwait(false);
    }
}
