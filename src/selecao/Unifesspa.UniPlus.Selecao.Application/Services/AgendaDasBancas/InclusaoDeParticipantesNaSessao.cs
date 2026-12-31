namespace Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Confere e grava a entrada de pessoas em uma sessão, inclusive as que saem de outra, com os bloqueios já tomados
/// (<see cref="TravasDaAgenda"/>).
/// </summary>
public sealed class InclusaoDeParticipantesNaSessao(
    SessaoParaAlterar sessoes, LeituraDasRegrasDaChamada chamadas, IAgendaDasBancasRepository agenda, GravacaoDaAgenda gravacao)
{
    internal async Task<(Result<SessaoDaBancaGravadaDto> Resposta, IEnumerable<object> Mensagens)> IncluirAsync(
        PedidoDeInclusao pedido, MotivoDaRemarcacaoPreparado motivo,
        PessoaDaBanca autora, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        Result<SessaoAgendada> obtida = await sessoes.ObterAsync(pedido.Alvo, instante, cancellationToken).ConfigureAwait(false);
        if (obtida.Value is not { } sessao)
        {
            return (Result<SessaoDaBancaGravadaDto>.ValidationFailure(obtida.Errors), []);
        }

        (Result<InclusaoConferida> conferida, IReadOnlyList<AvaliacaoNaAgenda> avaliacoes) = await ConferirAsync(sessao, pedido, motivo.Informado, instante, cancellationToken)
            .ConfigureAwait(false);
        return conferida.IsSuccess
            ? await GravarAsync(sessao, conferida.Value!, pedido, avaliacoes, motivo.Cifrado, autora, cancellationToken).ConfigureAwait(false)
            : (Result<SessaoDaBancaGravadaDto>.ValidationFailure(conferida.Errors), []);
    }

    private async Task<(Result<InclusaoConferida> Resultado, IReadOnlyList<AvaliacaoNaAgenda> Avaliacoes)> ConferirAsync(SessaoAgendada sessao, PedidoDeInclusao pedido, bool motivoInformado,
        DateTimeOffset instante, CancellationToken cancellationToken)
    {
        ParticipantesNoPedido participantes = pedido.Participantes;
        BancaNaChamada banca = new(sessao.ProcessoSeletivoId, sessao.BancaId, sessao.ChamadaId);
        IReadOnlyList<AvaliacaoNaAgenda>? avaliacoes = participantes.QuantidadeAceita
            ? await agenda.ListarAvaliacoesNaAgendaAsync(banca, participantes.ConvocacaoIds, cancellationToken).ConfigureAwait(false) : null;
        PrimeiroDiaPermitido primeiroDia = await chamadas.PrimeiroDiaAsync(sessao, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<Guid> jaParticiparam = await agenda.ListarConvocacoesQueJaParticiparamAsync(sessao.Id, cancellationToken).ConfigureAwait(false);
        return (sessao.ConferirInclusao(new(participantes.Todos, motivoInformado), avaliacoes, primeiroDia, jaParticiparam, pedido.Recusas, instante), avaliacoes ?? []);
    }

    private async Task<(Result<SessaoDaBancaGravadaDto> Resposta, IEnumerable<object> Mensagens)> GravarAsync(
        SessaoAgendada sessao, InclusaoConferida conferida, PedidoDeInclusao pedido, IReadOnlyList<AvaliacaoNaAgenda> avaliacoes,
        TextoSensivelCifrado? motivo, PessoaDaBanca autora, CancellationToken cancellationToken)
    {
        agenda.Adicionar(sessao.Incluir(conferida, motivo, autora));
        List<object> mensagens = [];
        PedidosDeAtualizacaoDasSalas.PedirNaInclusao(sessao, mensagens);
        await PedidosDeAtualizacaoDasSalas.PedirParaOrigensAsync(agenda, avaliacoes, pedido.Participantes.Todos, mensagens, cancellationToken).ConfigureAwait(false);
        return await gravacao.GravarComAvisosAsync(sessao, SessaoDaBancaErrors.PrecondicaoFalhou(), cancellationToken, mensagens).ConfigureAwait(false);
    }
}
