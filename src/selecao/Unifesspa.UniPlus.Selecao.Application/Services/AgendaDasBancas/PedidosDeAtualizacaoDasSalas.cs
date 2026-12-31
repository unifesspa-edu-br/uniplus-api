namespace Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas;

using Unifesspa.UniPlus.Selecao.Application.Commands.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

internal static class PedidosDeAtualizacaoDasSalas
{
    internal static void Pedir(SessaoAgendada sessao, bool temPessoas, ICollection<object> mensagens)
    {
        if (sessao.Forma == FormaDaSessao.Presencial) return;
        sessao.AtualizarSalas(temPessoas);
        mensagens.Add(new AtualizarSalasDaSessao(sessao.ProcessoSeletivoId, sessao.BancaId, sessao.Id));
    }

    internal static void PedirNaInclusao(SessaoAgendada sessao, ICollection<object> mensagens)
    {
        if (sessao.Salas is null || sessao.Salas.PrecisamDePedidoNaInclusao)
            Pedir(sessao, true, mensagens);
        else
            PedirConvites(sessao, mensagens);
    }

    internal static void PedirConvites(SessaoAgendada sessao, ICollection<object> mensagens)
    {
        if (sessao.Salas?.PedirConvites() == true)
            mensagens.Add(new AtualizarSalasDaSessao(sessao.ProcessoSeletivoId, sessao.BancaId, sessao.Id));
    }

    internal static void TentarDeNovo(SessaoAgendada sessao, ICollection<object> mensagens)
    {
        if (sessao.Salas?.TentarDeNovo() == true)
            mensagens.Add(new AtualizarSalasDaSessao(sessao.ProcessoSeletivoId, sessao.BancaId, sessao.Id));
    }

    internal static async Task PedirParaOrigensAsync(IAgendaDasBancasRepository agenda, IReadOnlyList<AvaliacaoNaAgenda> avaliacoes,
        IReadOnlyList<ParticipantePedido> pedidos, ICollection<object> mensagens, CancellationToken cancellationToken)
    {
        Guid[] anteriores = [.. pedidos.Select(static p => p.ParticipacaoAnteriorId).OfType<Guid>()];
        if (anteriores.Length == 0) return;
        foreach (SessaoAgendada origem in avaliacoes.Select(static a => a.ParticipacaoVigente?.Sessao).OfType<SessaoAgendada>().DistinctBy(static s => s.Id))
        {
            IReadOnlyList<Guid> vigentes = await agenda.ListarParticipacoesVigentesAsync(origem.Id, cancellationToken).ConfigureAwait(false);
            if (!vigentes.Except(anteriores).Any()) Pedir(origem, false, mensagens);
            else PedirConvites(origem, mensagens);
        }
    }
}
