namespace Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Confere e grava a alteração de uma sessão e o registro de como ela estava, com os bloqueios já tomados (<see cref="TravasDaAgenda"/>).
/// </summary>
public sealed class AlteracaoDosDadosDaSessao(
    SessaoParaAlterar sessoes, LeituraDasRegrasDaChamada chamadas, LocalDaSessaoPresencial locais, IAgendaDasBancasRepository agenda,
    GravacaoDaAgenda gravacao)
{
    internal async Task<(Result<SessaoDaBancaGravadaDto> Resposta, IEnumerable<object> Mensagens)> AlterarAsync(
        PedidoDeAlteracao pedido, MotivoDaRemarcacaoPreparado motivo,
        PessoaDaBanca autora, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        Result<SessaoAgendada> obtida = await sessoes.ObterAsync(pedido.Alvo, instante, cancellationToken).ConfigureAwait(false);
        if (obtida.Value is not { } sessao)
        {
            return (Result<SessaoDaBancaGravadaDto>.ValidationFailure(obtida.Errors), []);
        }

        Result<AlteracaoConferida> conferida = await ConferirAsync(sessao, pedido, motivo.Informado, instante, cancellationToken)
            .ConfigureAwait(false);
        return conferida.IsSuccess
            ? await GravarAsync(sessao, conferida.Value!, motivo.Cifrado, autora, cancellationToken).ConfigureAwait(false)
            : (Result<SessaoDaBancaGravadaDto>.ValidationFailure(conferida.Errors), []);
    }

    private async Task<Result<AlteracaoConferida>> ConferirAsync(SessaoAgendada sessao, PedidoDeAlteracao pedido, bool motivoInformado,
        DateTimeOffset instante, CancellationToken cancellationToken)
    {
        PrimeiroDiaPermitido primeiroDia = await chamadas.PrimeiroDiaAsync(sessao, cancellationToken).ConfigureAwait(false);
        BancaNaChamada banca = new(sessao.ProcessoSeletivoId, sessao.BancaId, sessao.ChamadaId);
        SessaoPedida pedida = await locais
            .CompletarAsync(pedido.Sessao, sessao.Forma, banca, sessao.VersaoConfiguracaoId, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<RegistroDaBancaNaParticipacao> registros = await agenda
            .ListarRegistrosDaSessaoAsync(sessao.Id, cancellationToken).ConfigureAwait(false);
        RemarcacaoDaSessao remarcacao = new(RegistroDaBancaNaParticipacao.MaisRestritiva(registros), motivoInformado);
        return sessao.ConferirAlteracao(pedida, primeiroDia, remarcacao, pedido.Recusas, instante);
    }

    private async Task<(Result<SessaoDaBancaGravadaDto> Resposta, IEnumerable<object> Mensagens)> GravarAsync(
        SessaoAgendada sessao, AlteracaoConferida conferida, TextoSensivelCifrado? motivo, PessoaDaBanca autora, CancellationToken cancellationToken)
    {
        IReadOnlyList<Guid> vigentes = await agenda.ListarParticipacoesVigentesAsync(sessao.Id, cancellationToken).ConfigureAwait(false);
        int remarcacao = sessao.NumeroDaRemarcacao;
        agenda.Adicionar(sessao.Alterar(conferida, motivo, autora, vigentes));
        List<object> mensagens = [];
        if (sessao.NumeroDaRemarcacao != remarcacao) PedidosDeAtualizacaoDasSalas.Pedir(sessao, vigentes.Count > 0, mensagens);
        return await gravacao.GravarComAvisosAsync(sessao, SessaoDaBancaErrors.PrecondicaoFalhou(), cancellationToken, mensagens).ConfigureAwait(false);
    }
}
