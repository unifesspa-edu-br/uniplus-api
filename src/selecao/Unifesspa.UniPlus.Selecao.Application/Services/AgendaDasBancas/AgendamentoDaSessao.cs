namespace Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Confere e grava uma sessão nova, com os bloqueios já tomados (<see cref="TravasDaAgenda"/>).</summary>
public sealed class AgendamentoDaSessao(
    AcessoAAgendaSobTrava acessos, IAgendaDasBancasRepository agenda, LeituraDasRegrasDaChamada chamadas, LocalDaSessaoPresencial locais,
    GravacaoDaAgenda gravacao)
{
    internal async Task<(Result<SessaoDaBancaGravadaDto> Resposta, IEnumerable<object> Mensagens)> AgendarAsync(
        PedidoDeAgendamento pedido, MotivoDaRemarcacaoPreparado motivo,
        PessoaDaBanca autora, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        if (await acessos.RecusaAsync(pedido.Acesso, pedido.Banca.ProcessoSeletivoId, instante, cancellationToken).ConfigureAwait(false) is { } recusa)
        {
            return (Result<SessaoDaBancaGravadaDto>.Failure(recusa), []);
        }

        ParticipantesPedidos participantes = new(pedido.Participantes.Todos, motivo.Informado);
        (Result<AgendamentoConferido> conferido, IReadOnlyList<AvaliacaoNaAgenda> avaliacoes) =
            await ConferirAsync(pedido, participantes, instante, cancellationToken).ConfigureAwait(false);
        return conferido.IsSuccess
            ? await GravarAsync(conferido.Value!, pedido, avaliacoes, motivo.Cifrado, autora, cancellationToken).ConfigureAwait(false)
            : (Result<SessaoDaBancaGravadaDto>.ValidationFailure(conferido.Errors), []);
    }

    private async Task<(Result<AgendamentoConferido> Resultado, IReadOnlyList<AvaliacaoNaAgenda> Avaliacoes)> ConferirAsync(
        PedidoDeAgendamento pedido, ParticipantesPedidos participantes, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        RegrasDaChamada? regras = pedido.ChamadaInformada
            ? await chamadas.LerAsync(pedido.Banca, cancellationToken).ConfigureAwait(false) : null;
        IReadOnlyList<AvaliacaoNaAgenda>? avaliacoes = pedido is { ChamadaInformada: true, Participantes.QuantidadeAceita: true }
            ? await agenda.ListarAvaliacoesNaAgendaAsync(pedido.Banca, pedido.Participantes.ConvocacaoIds, cancellationToken).ConfigureAwait(false) : null;
        SessaoPedida sessao = regras is null ? pedido.Sessao : await locais
            .CompletarAsync(pedido.Sessao, regras.Forma, pedido.Banca, regras.VersaoConfiguracaoId, cancellationToken).ConfigureAwait(false);
        return (SessaoAgendada.ConferirAgendamento(pedido.Banca, sessao, participantes, avaliacoes, regras, pedido.Recusas, instante), avaliacoes ?? []);
    }

    // A sessão nova não disputa com ninguém: a que pode ter mudado é a de onde alguém sai.
    private async Task<(Result<SessaoDaBancaGravadaDto> Resposta, IEnumerable<object> Mensagens)> GravarAsync(
        AgendamentoConferido conferido, PedidoDeAgendamento pedido, IReadOnlyList<AvaliacaoNaAgenda> avaliacoes,
        TextoSensivelCifrado? motivo, PessoaDaBanca autora, CancellationToken cancellationToken)
    {
        List<object> mensagens = [];
        SessaoAgendada sessao = Incluir(conferido, motivo, autora, mensagens);
        await PedidosDeAtualizacaoDasSalas.PedirParaOrigensAsync(agenda, avaliacoes, pedido.Participantes.Todos, mensagens, cancellationToken).ConfigureAwait(false);
        return await gravacao.GravarComAvisosAsync(sessao, SessaoDaBancaErrors.ParticipacaoCitadaNaoVigente(), cancellationToken, mensagens).ConfigureAwait(false);
    }

    internal IReadOnlyList<object> AgendarAutomaticamente(BancaNaChamada banca, SessaoPedida pedida,
        AvaliacaoNaAgenda avaliacao, RegrasDaChamada regras, DateTimeOffset instante)
    {
        ParticipantesPedidos participantes = new([new(avaliacao.ConvocacaoId, null)], false);
        Result<AgendamentoConferido> resultado = SessaoAgendada.ConferirAgendamento(banca, pedida, participantes, [avaliacao], regras, [], instante);
        if (resultado.IsFailure)
            throw new InvalidOperationException($"A marcação da entrevista foi recusada: {string.Join(", ", resultado.Errors.Select(static e => e.Error.Code))}.");
        List<object> mensagens = [];
        SessaoAgendada sessao = Incluir(resultado.Value!, null, null, mensagens);
        return [.. sessao.DequeueDomainEvents(), .. mensagens];
    }

    private SessaoAgendada Incluir(AgendamentoConferido conferido, TextoSensivelCifrado? motivo, PessoaDaBanca? autora, ICollection<object> mensagens)
    {
        (SessaoAgendada sessao, IReadOnlyList<ParticipanteDaSessao> participantes) = SessaoAgendada.Agendar(conferido, motivo, autora);
        agenda.Adicionar(sessao, participantes);
        PedidosDeAtualizacaoDasSalas.Pedir(sessao, true, mensagens);
        return sessao;
    }
}
