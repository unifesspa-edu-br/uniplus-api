namespace Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas.Salas;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;

internal sealed class EnvioDosConvites(IAgendaDoGoogle agenda, ConvidadosDasSalas convidados)
{
    internal async Task<ConvidadosDaSessao?> LerAsync(AtualizarSalasDaSessao pedido, PosseDasSalas posse, CancellationToken ct)
    {
        TrabalhoDaSala? sala = new[] { posse.Entrevista, posse.Discussao }
            .FirstOrDefault(s => s?.Situacao == SituacaoDaSala.Pronta);
        return sala is null ? null : await convidados.LerAsync(new(pedido.SessaoId, pedido.ProcessoSeletivoId,
            pedido.BancaId, sala.Horario.Inicio), ct).ConfigureAwait(false);
    }

    internal async Task<ResultadoDaSala> EnviarAsync(TrabalhoDaSala sala, IReadOnlyCollection<string> enderecos,
        bool faltaEmail, TimeProvider relogio, CancellationToken ct)
    {
        ResultadoDaSala resultado = new(DesfechoDoTrabalho.Incompleto, false, sala.SalaId, null, false, false);
        if (relogio.GetUtcNow() >= sala.ComecarAte) return resultado;
        RespostaDaAgenda resposta = await agenda.AtualizarConvidadosAsync(sala.EventoId, enderecos, ct).ConfigureAwait(false);
        return resultado with
        {
            Desfecho = resposta.Desfecho switch
            {
                DesfechoDaAgenda.Concluida => faltaEmail ? DesfechoDoTrabalho.ConvitesEnviadosSemTodaABanca : DesfechoDoTrabalho.ConvitesEnviados,
                DesfechoDaAgenda.IntegracaoDesligada => DesfechoDoTrabalho.IntegracaoDesligada,
                DesfechoDaAgenda.Ausente or DesfechoDaAgenda.FalhaDefinitiva => DesfechoDoTrabalho.FalhaDefinitiva,
                _ => DesfechoDoTrabalho.Incompleto,
            }
        };
    }
}
