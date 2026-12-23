namespace Unifesspa.UniPlus.Selecao.Application.Commands.AtosDoProcesso;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProdutosPrevistos;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>
/// Confere, antes de publicar o resultado definitivo, o que os recursos contra os preliminares impedem (UNI-REQ-0161). A
/// correção de um definitivo publicado não passa por aqui, porque não abre prazo de recurso (UNI-REQ-0162).
/// </summary>
public sealed class ConferenciaDosRecursosAntesDoDefinitivo(RecursoContraOsItensPrevistos recursos)
{
    internal async Task<IReadOnlyList<FieldError>> RecusasAsync(
        PedidoDoAtoConferido pedido, ProdutoDoEditalConferido produto, CancellationToken cancellationToken)
    {
        if (produto.Declarado is not { Produto.Papel: PapelDaPublicacaoPrevista.Definitivo } item
            || pedido.Pedido.Correcao.Situacao != SituacaoDaCorrecaoPedida.SemCorrecao)
        {
            return [];
        }

        Result<RecursosContraOsPreliminares> lidos = await recursos.LerAsync(
            pedido.Dados.ProcessoSeletivoId, pedido.Estado!.Value.Instante.Instante, item.Vigente.Configuracao, item.Ciclos,
            cancellationToken).ConfigureAwait(false);

        return lidos.IsFailure
            ? lidos.Errors
            : [.. lidos.Value!.ImpedimentosDoDefinitivo(item.Produto, item.Vigente.Configuracao, item.Ciclos)
                .Select(ConferenciaDoProdutoDoEdital.RecusaDoImpedimento)];
    }
}
