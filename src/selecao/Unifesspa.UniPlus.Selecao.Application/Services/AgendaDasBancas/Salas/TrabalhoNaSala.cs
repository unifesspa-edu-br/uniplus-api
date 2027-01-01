namespace Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas.Salas;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;

internal sealed class TrabalhoNaSala(IAgendaDoGoogle agenda, ISalasDoGoogle salas, TimeProvider relogio)
{
    internal async Task<ResultadoDaSala> ExecutarAsync(TrabalhoDaSala trabalho, CancellationToken ct)
    {
        var resultado = new ResultadoDaSala(DesfechoDoTrabalho.Incompleto, false, trabalho.SalaId, null, false, false);
        if (Expirou(trabalho)) return resultado;
        if (trabalho.Situacao is SituacaoDaSala.PorCancelar or SituacaoDaSala.LinkInformado)
            return await CancelarAsync(trabalho, resultado, ct).ConfigureAwait(false);
        RespostaDaAgenda resposta = trabalho.Situacao == SituacaoDaSala.PorCriar
            ? await agenda.CriarOuRecuperarAsync(new(trabalho.EventoId, trabalho.MarcaDaOperacao, trabalho.Horario,
                trabalho.ToleranciaEmMinutos is { } minutos ? TextosDoAvisoDaSessao.Tolerancia(minutos) : null), ct).ConfigureAwait(false)
            : await agenda.ConsultarAsync(trabalho.EventoId, ct).ConfigureAwait(false);
        if (resposta.Desfecho != DesfechoDaAgenda.Concluida) return DaAgenda(resultado, resposta.Desfecho);
        resultado = resultado with { EventoCriado = trabalho.Situacao == SituacaoDaSala.PorCriar };
        return await TratarEventoAsync(trabalho, resultado, resposta.Evento!, ct).ConfigureAwait(false);
    }

    private async Task<ResultadoDaSala> CancelarAsync(TrabalhoDaSala trabalho, ResultadoDaSala resultado, CancellationToken ct)
    {
        RespostaDaAgenda resposta = await agenda.CancelarAsync(trabalho.EventoId, ct).ConfigureAwait(false);
        return resposta.Desfecho is DesfechoDaAgenda.Concluida or DesfechoDaAgenda.Ausente
            ? resultado with { Desfecho = DesfechoDoTrabalho.Cancelado } : DaAgenda(resultado, resposta.Desfecho);
    }

    private async Task<ResultadoDaSala> TratarEventoAsync(TrabalhoDaSala trabalho, ResultadoDaSala resultado,
        EventoDoGoogle evento, CancellationToken ct)
    {
        resultado = resultado with { Link = evento.Link };
        if (evento.Horario != trabalho.Horario)
        {
            RespostaDaAgenda resposta = await AjustarHorarioAsync(trabalho, evento, ct).ConfigureAwait(false);
            if (resposta.Desfecho != DesfechoDaAgenda.Concluida) return DaAgenda(resultado, resposta.Desfecho);
            evento = resposta.Evento!;
        }
        resultado = resultado with { Link = evento.Link };
        if (evento.Conferencia == SituacaoDaConferencia.Falhou)
            return resultado with { Desfecho = DesfechoDoTrabalho.FalhaDefinitiva };
        if (evento.Conferencia != SituacaoDaConferencia.Pronta || evento.Link is null) return resultado;
        return await ConfigurarAsync(trabalho, resultado, ct).ConfigureAwait(false);
    }

    private async Task<RespostaDaAgenda> AjustarHorarioAsync(TrabalhoDaSala trabalho, EventoDoGoogle evento, CancellationToken ct)
    {
        if (Expirou(trabalho)) return new(DesfechoDaAgenda.FalhaTemporaria);
        RespostaDaAgenda resposta = await agenda.MudarHorarioAsync(trabalho.EventoId, evento.ETag, trabalho.Horario, ct).ConfigureAwait(false);
        if (resposta.Desfecho != DesfechoDaAgenda.VersaoDivergente || Expirou(trabalho)) return resposta;
        resposta = await agenda.ConsultarAsync(trabalho.EventoId, ct).ConfigureAwait(false);
        if (resposta.Desfecho != DesfechoDaAgenda.Concluida) return resposta;
        if (Expirou(trabalho)) return new(DesfechoDaAgenda.FalhaTemporaria);
        if (resposta.Evento!.Horario == trabalho.Horario) return resposta;
        return await agenda.MudarHorarioAsync(trabalho.EventoId, resposta.Evento.ETag, trabalho.Horario, ct).ConfigureAwait(false);
    }

    private async Task<ResultadoDaSala> ConfigurarAsync(TrabalhoDaSala trabalho, ResultadoDaSala resultado, CancellationToken ct)
    {
        if (resultado.SalaId is null)
        {
            if (Expirou(trabalho)) return resultado;
            RespostaDaSala localizada = await salas.LocalizarAsync(resultado.Link!, ct).ConfigureAwait(false);
            if (localizada.Desfecho != DesfechoDaSala.Concluida) return DaSala(resultado, localizada.Desfecho);
            resultado = resultado with { SalaId = localizada.Sala!.Nome };
        }
        if (Expirou(trabalho)) return resultado;
        RespostaDaSala restricao = await salas.RestringirAsync(resultado.SalaId, ct).ConfigureAwait(false);
        if (restricao.Desfecho == DesfechoDaSala.IntegracaoDesligada) return DaSala(resultado, restricao.Desfecho);
        if (Expirou(trabalho)) return resultado;
        RespostaDaSala gravacao = await salas.DefinirGravacaoAsync(resultado.SalaId, trabalho.GravacaoDesejada, ct).ConfigureAwait(false);
        if (gravacao.Desfecho == DesfechoDaSala.IntegracaoDesligada) return DaSala(resultado, gravacao.Desfecho);
        return await ConferirAsync(trabalho, resultado, restricao, gravacao, ct).ConfigureAwait(false);
    }

    private async Task<ResultadoDaSala> ConferirAsync(TrabalhoDaSala trabalho, ResultadoDaSala resultado,
        RespostaDaSala restricao, RespostaDaSala gravacao, CancellationToken ct)
    {
        bool definitiva = restricao.Desfecho == DesfechoDaSala.FalhaDefinitiva || gravacao.Desfecho == DesfechoDaSala.FalhaDefinitiva;
        if (Expirou(trabalho)) return resultado;
        RespostaDaSala leitura = await salas.ConsultarAsync(resultado.SalaId!, ct).ConfigureAwait(false);
        if (leitura.Desfecho == DesfechoDaSala.IntegracaoDesligada) return DaSala(resultado, leitura.Desfecho);
        if (leitura.Desfecho != DesfechoDaSala.Concluida)
            return definitiva ? resultado with { Desfecho = DesfechoDoTrabalho.FalhaDefinitiva } : DaSala(resultado, leitura.Desfecho);
        resultado = resultado with { Restrita = leitura.Sala!.Restrita, GravacaoConfere = leitura.Sala.GravacaoLigada == trabalho.GravacaoDesejada };
        return resultado with
        {
            Desfecho = resultado.Restrita && resultado.GravacaoConfere ? DesfechoDoTrabalho.Concluido
            : definitiva ? DesfechoDoTrabalho.FalhaDefinitiva : DesfechoDoTrabalho.Incompleto
        };
    }

    private bool Expirou(TrabalhoDaSala trabalho) => relogio.GetUtcNow() >= trabalho.ComecarAte;

    private static ResultadoDaSala DaAgenda(ResultadoDaSala resultado, DesfechoDaAgenda desfecho) => resultado with
    {
        Desfecho = desfecho switch
        {
            DesfechoDaAgenda.Ausente => DesfechoDoTrabalho.EventoAusente,
            DesfechoDaAgenda.DeOutraOperacao or DesfechoDaAgenda.FalhaDefinitiva => DesfechoDoTrabalho.FalhaDefinitiva,
            DesfechoDaAgenda.IntegracaoDesligada => DesfechoDoTrabalho.IntegracaoDesligada,
            _ => DesfechoDoTrabalho.Incompleto,
        },
    };

    private static ResultadoDaSala DaSala(ResultadoDaSala resultado, DesfechoDaSala desfecho) => resultado with
    {
        Desfecho = desfecho switch
        {
            DesfechoDaSala.FalhaDefinitiva => DesfechoDoTrabalho.FalhaDefinitiva,
            DesfechoDaSala.IntegracaoDesligada => DesfechoDoTrabalho.IntegracaoDesligada,
            _ => DesfechoDoTrabalho.Incompleto,
        },
    };
}
