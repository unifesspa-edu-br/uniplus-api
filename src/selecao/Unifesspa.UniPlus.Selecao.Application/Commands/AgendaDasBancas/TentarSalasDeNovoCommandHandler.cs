namespace Unifesspa.UniPlus.Selecao.Application.Commands.AgendaDasBancas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

public static class TentarSalasDeNovoCommandHandler
{
    public static async Task<(Result<SessaoDaBancaGravadaDto> Resposta, IEnumerable<object> Mensagens)> Handle(
        TentarSalasDeNovoCommand command, TravasDaAgenda travas, SessaoParaAlterar sessoes, GravacaoDaAgenda gravacao,
        AutoriaDoAto autoria, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(travas);
        ArgumentNullException.ThrowIfNull(sessoes);
        ArgumentNullException.ThrowIfNull(gravacao);
        ArgumentNullException.ThrowIfNull(autoria);
        await travas.TomarAsync(command.Sessao, participantes: [], cancellationToken).ConfigureAwait(false);
        Result<SessaoAgendada> obtida = await sessoes.ObterAsync(command.Sessao, autoria.Agora(), cancellationToken).ConfigureAwait(false);
        if (obtida.Value is not { } sessao) return (Result<SessaoDaBancaGravadaDto>.ValidationFailure(obtida.Errors), []);
        List<object> mensagens = [];
        PedidosDeAtualizacaoDasSalas.TentarDeNovo(sessao, mensagens);
        return await gravacao.GravarComAvisosAsync(sessao, SessaoDaBancaErrors.PrecondicaoFalhou(), cancellationToken, mensagens).ConfigureAwait(false);
    }
}
