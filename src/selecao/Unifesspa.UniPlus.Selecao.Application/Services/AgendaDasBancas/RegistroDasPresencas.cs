namespace Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Confere e grava os registros de presença e de falta de uma sessão, com os bloqueios já tomados (<see cref="TravasDaAgenda"/>).</summary>
public sealed class RegistroDasPresencas(SessaoParaAlterar sessoes, LeituraDaSituacaoDaBanca situacoes, MotivosDaFaltaNaChamada motivos,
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

    /// <summary>Falha sozinha quando não se consegue ler se o resultado já foi publicado.</summary>
    private async Task<Result<PresencasConferidas>> ConferirAsync(
        SessaoAgendada sessao, PresencasPreparadas pedido, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        Result<SituacaoDaBancaNaChamada> situacao = await situacoes
            .LerAsync(pedido.Alvo.Acesso.Ato, sessao.ProcessoSeletivoId, sessao.ChamadaId, instante, cancellationToken).ConfigureAwait(false);
        if (situacao.IsFailure)
        {
            return Result<PresencasConferidas>.Failure(situacao.Error!);
        }

        Guid[] participacoes = [.. pedido.Pedidas.Registros.Select(static registro => registro.ParticipacaoId).OfType<Guid>().Distinct()];
        PresencasLidas lidas = new(
            await agenda.ListarPresencasAsync(sessao.Id, participacoes, cancellationToken).ConfigureAwait(false),
            await MotivosAsync(sessao, cancellationToken).ConfigureAwait(false), situacao.Value!.ResultadoPublicado);
        return sessao.ConferirPresencas(pedido.Pedidas, lidas, instante);
    }

    private async Task<IReadOnlyCollection<Guid>> MotivosAsync(SessaoAgendada sessao, CancellationToken cancellationToken)
    {
        IReadOnlyDictionary<Guid, IReadOnlyList<MotivoParaDecidirDto>> daVersao = await motivos
            .LerAsync(sessao.ProcessoSeletivoId, sessao.BancaId, [sessao.VersaoConfiguracaoId], cancellationToken).ConfigureAwait(false);
        return [.. daVersao[sessao.VersaoConfiguracaoId].Select(static motivo => motivo.MotivoDeDecisaoId)];
    }

    private Task<Result<SessaoDaBancaGravadaDto>> GravarAsync(SessaoAgendada sessao, PresencasConferidas conferidas,
        TextoSensivelCifrado? justificativa, PessoaDaBanca autora, CancellationToken cancellationToken)
    {
        agenda.Adicionar(sessao.RegistrarPresencas(conferidas, justificativa, autora));
        return gravacao.GravarAsync(sessao, SessaoDaBancaErrors.PrecondicaoFalhou(), cancellationToken);
    }
}
