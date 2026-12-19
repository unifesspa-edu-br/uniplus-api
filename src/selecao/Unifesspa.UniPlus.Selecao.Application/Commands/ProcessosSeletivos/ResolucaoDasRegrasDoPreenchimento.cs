namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Domain.Entities;
using Domain.Interfaces;
using Domain.ProcessosSeletivos.Vagas;
using Domain.ValueObjects;

internal static class ResolucaoDasRegrasDoPreenchimento
{
    internal static async Task<PreenchimentoDeclarado> ResolverAsync(
        DefinirPreenchimentoDasVagasCommand pedido, IRegraCatalogoReader catalogo, CancellationToken cancellationToken)
    {
        RegraCitada? ocupacao = await ResolverRegraAsync(pedido.RegraDeOcupacao, catalogo, cancellationToken).ConfigureAwait(false);
        RegraCitada? quadro = await ResolverRegraAsync(pedido.RegraDoQuadroDeRemanejamento, catalogo, cancellationToken).ConfigureAwait(false);
        RegraCitada? momento = await ResolverRegraAsync(pedido.RegraDoMomentoDoRemanejamento, catalogo, cancellationToken).ConfigureAwait(false);
        LinhaDeclarada?[]? linhas = pedido.QuadroDeRemanejamento?
            .Select(linha => new LinhaDeclarada(linha?.ModalidadeCodigo, linha?.Destinos)).ToArray();
        return new PreenchimentoDeclarado(ocupacao, quadro, momento, pedido.OrdemDeOcupacao, linhas);
    }

    private static async Task<RegraCitada?> ResolverRegraAsync(
        ReferenciaRegraInput? referencia, IRegraCatalogoReader catalogo, CancellationToken cancellationToken)
    {
        if (referencia is null)
        {
            return null;
        }

        RegraCatalogo? regra = referencia.Codigo is null || referencia.Versao is null ? null
            : await catalogo.ObterAsync(referencia.Codigo, referencia.Versao, cancellationToken).ConfigureAwait(false);
        return new RegraCitada(regra is null ? null : RegraDoCatalogoCitada.De(regra));
    }
}
