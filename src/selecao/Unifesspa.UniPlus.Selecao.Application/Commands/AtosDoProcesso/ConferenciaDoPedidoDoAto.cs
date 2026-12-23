namespace Unifesspa.UniPlus.Selecao.Application.Commands.AtosDoProcesso;

using Services;

using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// Confere o que todo pedido de publicação de ato tem em comum, nesta ordem: o instante do comando; a forma, sem ler
/// nada; o estado do processo e os documentos. O instante que não se resolve é defeito de instalação e é a única causa
/// da resposta, sem ler mais nada. O estado do processo recusado impede as consultas, mas não a forma, que já foi
/// conferida.
/// </summary>
public sealed class ConferenciaDoPedidoDoAto(
    ConferenciaDoProcessoDivulgado processos,
    LeituraDoInstanteDoComando instantes,
    ConferenciaDosDocumentosDoAto documentos)
{
    /// <param name="dados">O pedido.</param>
    /// <param name="formaPropria">As recusas de forma que só este tipo de pedido tem.</param>
    /// <param name="faseDoAto">A fase em nome da qual o ato sai, que limita os documentos aceitos; nula no ato avulso.</param>
    /// <param name="cancellationToken">Cancela a conferência.</param>
    internal async Task<PedidoDoAtoConferido> ConferirAsync(
        IDadosDoAtoPublicado dados, IReadOnlyList<FieldError> formaPropria, Guid? faseDoAto, CancellationToken cancellationToken)
    {
        Result<InstanteDoComando> instante = instantes.Ler();
        if (instante.IsFailure)
        {
            return PedidoDoAtoConferido.SemInstante(dados, instante.Error!);
        }

        PedidoDoAtoDoProcesso pedido = PedidoDoAtoDoProcesso.De(dados, formaPropria);

        Result<ProcessoDivulgadoConferido> processo = await processos.ConferirAsync(dados.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);

        return processo.IsFailure
            ? new(dados, pedido, null, processo.Errors, ResultadoDosDocumentos.NaoLido)
            : await ConferirDocumentosAsync(dados, pedido, faseDoAto, new(processo.Value!, instante.Value), cancellationToken).ConfigureAwait(false);
    }

    private async Task<PedidoDoAtoConferido> ConferirDocumentosAsync(
        IDadosDoAtoPublicado dados, PedidoDoAtoDoProcesso pedido, Guid? faseDoAto, EstadoDoPedidoConferido estado,
        CancellationToken cancellationToken)
    {
        ResultadoDosDocumentos lidos = await documentos
            .ConferirAsync(dados.ProcessoSeletivoId, faseDoAto, pedido.Documentos, cancellationToken).ConfigureAwait(false);

        return new(dados, pedido, estado, [], lidos);
    }
}
