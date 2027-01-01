namespace Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Confere e grava os registros de presença e de falta de uma sessão, com os bloqueios já tomados (<see cref="TravasDaAgenda"/>).</summary>
public sealed class RegistroDasPresencas(SessaoParaAlterar sessoes, LeituraParaRegistrarPresencas leitura,
    IAgendaDasBancasRepository agenda, GravacaoDaAgenda gravacao)
{
    internal async Task<Result<SessaoDaBancaGravadaDto>> RegistrarAsync(
        PresencasPreparadas pedido, PessoaDaBanca autora, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        Result<SessaoAgendada> obtida = await sessoes.ObterAsync(pedido.Alvo, instante, cancellationToken).ConfigureAwait(false);
        if (obtida.Value is not { } sessao)
        {
            return Result<SessaoDaBancaGravadaDto>.ValidationFailure(obtida.Errors);
        }

        Result<PresencasConferidas> conferidas = await ConferirAsync(sessao, pedido, instante, cancellationToken).ConfigureAwait(false);
        return conferidas.IsSuccess
            ? await GravarAsync(sessao, conferidas.Value!, pedido.Justificativa, autora, cancellationToken).ConfigureAwait(false)
            : Result<SessaoDaBancaGravadaDto>.ValidationFailure(conferidas.Errors);
    }

    internal async Task<Result<PresencasConferidas>> ConferirAsync(
        SessaoAgendada sessao, PresencasPreparadas pedido, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        Result<PresencasLidas> lidas = await leitura.LerAsync(sessao, pedido, instante, cancellationToken).ConfigureAwait(false);
        return lidas.IsSuccess
            ? sessao.ConferirPresencas(pedido.Pedidas, lidas.Value!, instante)
            : Result<PresencasConferidas>.Failure(lidas.Error!);
    }

    private async Task<Result<SessaoDaBancaGravadaDto>> GravarAsync(SessaoAgendada sessao, PresencasConferidas conferidas,
        TextoSensivelCifrado? justificativa, PessoaDaBanca autora, CancellationToken cancellationToken)
    {
        await AdicionarAsync(sessao, conferidas, justificativa, autora, cancellationToken).ConfigureAwait(false);
        return await gravacao.GravarAsync(sessao, SessaoDaBancaErrors.PrecondicaoFalhou(), cancellationToken).ConfigureAwait(false);
    }

    internal Task AdicionarAsync(SessaoAgendada sessao, PresencasConferidas conferidas,
        TextoSensivelCifrado? justificativa, PessoaDaBanca autora, CancellationToken cancellationToken) =>
        agenda.AdicionarPresencasAsync(sessao.RegistrarPresencas(conferidas, justificativa, autora), cancellationToken);
}
