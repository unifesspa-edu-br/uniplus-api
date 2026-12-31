namespace Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Confere e grava os links informados à mão e o registro de como a sessão estava, com os bloqueios já tomados
/// (<see cref="TravasDaAgenda"/>). Os links gravados são decifrados só para a comparação, com o acesso à sessão registrado antes, e os
/// novos são cifrados depois de conferidos.
/// </summary>
public sealed class InformacaoDosLinksDaSessao(
    SessaoParaAlterar sessoes, AberturaDosLinksDaSessao abertura, ICifradorDeLinkDaSala cifrador, IAgendaDasBancasRepository agenda,
    GravacaoDaAgenda gravacao, IIntegracaoDasSalas integracao)
{
    internal async Task<(Result<SessaoDaBancaGravadaDto> Resposta, IEnumerable<object> Mensagens)> InformarAsync(
        InformarLinksDaSessaoCommand command, PessoaDaBanca autora, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        Result<SessaoAgendada> obtida = await sessoes.ObterAsync(command.Sessao, instante, cancellationToken).ConfigureAwait(false);
        if (obtida.Value is not { } sessao)
        {
            return (Result<SessaoDaBancaGravadaDto>.ValidationFailure(obtida.Errors), []);
        }

        LinksAbertos gravados = await AbrirGravadosAsync(command.Sessao.Acesso, sessao, cancellationToken).ConfigureAwait(false);
        Result<LinksConferidos> conferidos = sessao.ConferirLinks(command.Links, gravados, instante, integracao.Ligada);
        return conferidos.IsSuccess
            ? await GravarAsync(sessao, conferidos.Value!, autora, cancellationToken).ConfigureAwait(false)
            : (Result<SessaoDaBancaGravadaDto>.ValidationFailure(conferidos.Errors), []);
    }

    private async Task<(Result<SessaoDaBancaGravadaDto> Resposta, IEnumerable<object> Mensagens)> GravarAsync(
        SessaoAgendada sessao, LinksConferidos conferidos, PessoaDaBanca autora, CancellationToken cancellationToken)
    {
        LinkDaSalaCifrado? entrevista = await CifrarAsync(conferidos.Entrevista, cancellationToken).ConfigureAwait(false);
        LinkDaSalaCifrado? discussao = await CifrarAsync(conferidos.Discussao, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<Guid> vigentes = conferidos.TrocaOLinkDaEntrevista
            ? await agenda.ListarParticipacoesVigentesAsync(sessao.Id, cancellationToken).ConfigureAwait(false) : [];
        agenda.Adicionar(sessao.InformarLinks(conferidos, entrevista, discussao, autora, vigentes));
        object[] mensagens = sessao.Salas is { } salas && (salas.Entrevista.TemEventoALimpar || salas.Discussao.TemEventoALimpar)
            ? [new AtualizarSalasDaSessao(sessao.ProcessoSeletivoId, sessao.BancaId, sessao.Id)] : [];
        return await gravacao.GravarComAvisosAsync(sessao, SessaoDaBancaErrors.PrecondicaoFalhou(), cancellationToken, mensagens).ConfigureAwait(false);
    }

    // Sem link gravado não há o que decifrar, e nada se registra além do acesso da rota.
    private Task<LinksAbertos> AbrirGravadosAsync(AcessoAAgendaDasBancas acesso, SessaoAgendada sessao, CancellationToken cancellationToken) =>
        sessao is { LinkDaEntrevista: null, LinkDaDiscussao: null }
            ? Task.FromResult(new LinksAbertos(null, null))
            : abertura.RegistrarEDecifrarAsync(acesso, sessao.Id, new(sessao.LinkDaEntrevista, sessao.LinkDaDiscussao), cancellationToken);

    private async Task<LinkDaSalaCifrado?> CifrarAsync(LinkDaSala? link, CancellationToken cancellationToken) =>
        link is null ? null : await cifrador.CifrarAsync(link, cancellationToken).ConfigureAwait(false);
}
