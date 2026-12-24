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
    SessaoParaAlterar sessoes, LeituraDasRegrasDaChamada chamadas, IAgendaDasBancasRepository agenda, GravacaoDaAgenda gravacao)
{
    internal async Task<Result<SessaoDaBancaGravadaDto>> AlterarAsync(
        PedidoDeAlteracao pedido, PessoaDaBanca autora, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        Result<SessaoAgendada> obtida = await sessoes.ObterAsync(pedido.Alvo, instante, cancellationToken).ConfigureAwait(false);
        if (obtida.Value is not { } sessao)
        {
            return Result<SessaoDaBancaGravadaDto>.ValidationFailure(obtida.Errors);
        }

        PrimeiroDiaPermitido primeiroDia = await chamadas.PrimeiroDiaAsync(sessao, cancellationToken).ConfigureAwait(false);
        Result<AlteracaoConferida> conferida = sessao.ConferirAlteracao(pedido.Sessao, primeiroDia, pedido.Recusas, instante);
        return conferida.IsSuccess
            ? await GravarAsync(sessao, conferida.Value!, autora, cancellationToken).ConfigureAwait(false)
            : Result<SessaoDaBancaGravadaDto>.ValidationFailure(conferida.Errors);
    }

    private Task<Result<SessaoDaBancaGravadaDto>> GravarAsync(
        SessaoAgendada sessao, AlteracaoConferida conferida, PessoaDaBanca autora, CancellationToken cancellationToken)
    {
        agenda.Adicionar(sessao.Alterar(conferida, autora));
        return gravacao.GravarAsync(sessao, SessaoDaBancaErrors.PrecondicaoFalhou(), cancellationToken);
    }
}
