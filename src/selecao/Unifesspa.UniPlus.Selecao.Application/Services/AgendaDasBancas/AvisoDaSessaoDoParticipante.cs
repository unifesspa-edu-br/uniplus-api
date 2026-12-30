namespace Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas;

using System.Globalization;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using Unifesspa.UniPlus.Application.Abstractions.Email;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Events;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>
/// Registra o pedido de e-mail que avisa a pessoa convocada da sessão dela, na transação de quem chama. Só o estado atual é
/// avisado, e os pedidos anteriores cujo envio não começou são cancelados.
/// </summary>
public sealed partial class AvisoDaSessaoDoParticipante(
    IAgendaDasBancasRepository agenda, DestinatarioDoAvisoDaSessao destinatarios, MontagemDoAvisoDaSessao montagem,
    IRegistroDePedidosDeEmail registro, IOptions<AvisoDaSessaoOptions> opcoes, MetricasDoAvisoDaSessao metricas,
    ILogger<AvisoDaSessaoDoParticipante> logger)
{
    /// <returns>O pedido a entregar; vazio quando não há o que enviar ou o pedido já existia.</returns>
    /// <exception cref="InvalidOperationException">A participação do aviso não existe.</exception>
    internal async Task<IReadOnlyList<EntregarEmail>> AvisarAsync(
        SessaoDoParticipanteDefinidaEvent definida, CancellationToken cancellationToken)
    {
        ParticipacaoParaAvisar participacao = await LerSobATravaAsync(definida.ParticipacaoId, cancellationToken).ConfigureAwait(false);
        if (!participacao.Vigente || participacao.Sessao.NumeroDoAviso != definida.NumeroDoAviso) return [];
        await registro.CancelarNaoIniciadosAsync(PedidosAnteriores(participacao), cancellationToken).ConfigureAwait(false);
        if (!PaginaDisponivel(participacao.Sessao.ProcessoSeletivoId)) return [];
        if (await destinatarios.LerAsync(participacao, cancellationToken).ConfigureAwait(false) is not { } destinatario) return [];
        return await RegistrarAsync(participacao, destinatario, definida.EhAlteracao || participacao.TemParticipacaoAnterior, cancellationToken).ConfigureAwait(false);
    }

    private bool PaginaDisponivel(Guid processoSeletivoId)
    {
        if (opcoes.Value.Disponivel) return true;
        metricas.SemPaginaDeAgendamentos();
        LogSemPaginaDeAgendamentos(logger, processoSeletivoId);
        return false;
    }

    [LoggerMessage(Level = LogLevel.Warning,
        Message = "O aviso da sessão do processo {ProcessoSeletivoId} não foi enviado: falta Selecao:AvisoDaSessao:EnderecoDosAgendamentos.")]
    private static partial void LogSemPaginaDeAgendamentos(ILogger logger, Guid processoSeletivoId);

    /// <summary>O identificador do pedido de um aviso: o mesmo aviso tratado de novo não gera outro pedido.</summary>
    internal static Guid Identificador(Guid participacaoId, int numeroDoAviso) =>
        IdentificadorDoPedidoDeEmail.De(
            "selecao.sessao-do-participante", participacaoId.ToString(), numeroDoAviso.ToString(CultureInfo.InvariantCulture));

    private async Task<ParticipacaoParaAvisar> LerSobATravaAsync(Guid participacaoId, CancellationToken cancellationToken)
    {
        SessaoDaParticipacao sessao = await agenda.ObterSessaoDaParticipacaoAsync(participacaoId, cancellationToken).ConfigureAwait(false)
            ?? throw Inexistente(participacaoId);
        await agenda.TravarSessoesAsync([sessao.SessaoId], sessao.BancaId, cancellationToken).ConfigureAwait(false);
        return await agenda.ObterParaAvisarAsync(participacaoId, cancellationToken).ConfigureAwait(false)
            ?? throw Inexistente(participacaoId);
    }

    private async Task<IReadOnlyList<EntregarEmail>> RegistrarAsync(
        ParticipacaoParaAvisar participacao, Email destinatario, bool ehAlteracao, CancellationToken cancellationToken)
    {
        Guid mensagemId = Identificador(participacao.ParticipacaoId, participacao.Sessao.NumeroDoAviso);
        EnviarEmail email = await montagem.MontarAsync(mensagemId, participacao, destinatario, ehAlteracao, cancellationToken).ConfigureAwait(false);
        return await registro.RegistrarAsync([email], cancellationToken).ConfigureAwait(false);
    }

    // Os avisos anteriores desta participação e todos os das participações que ela substituiu.
    private static List<Guid> PedidosAnteriores(ParticipacaoParaAvisar participacao) =>
    [
        .. Avisos(participacao.ParticipacaoId, participacao.Sessao.NumeroDoAviso - 1),
        .. participacao.Anteriores.SelectMany(static anterior => Avisos(anterior.ParticipacaoId, anterior.NumeroDoAviso)),
    ];

    private static IEnumerable<Guid> Avisos(Guid participacaoId, int ultimo) =>
        Enumerable.Range(1, ultimo).Select(numero => Identificador(participacaoId, numero));

    private static InvalidOperationException Inexistente(Guid participacaoId) =>
        new($"A participação {participacaoId} do aviso da sessão não existe.");
}
