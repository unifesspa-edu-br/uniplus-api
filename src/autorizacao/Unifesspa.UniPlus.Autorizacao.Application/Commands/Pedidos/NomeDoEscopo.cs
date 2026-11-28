namespace Unifesspa.UniPlus.Autorizacao.Application.Commands.Pedidos;

using Unifesspa.UniPlus.Autorizacao.Application.Abstractions;
using Unifesspa.UniPlus.Autorizacao.Domain.Entities;
using Unifesspa.UniPlus.Governance.Contracts;

/// <summary>O escopo do pedido como a pessoa o lê nas mensagens: o nome da unidade, ou a instituição.</summary>
internal static class NomeDoEscopo
{
    public const string Instituicao = "Instituição";

    public static async Task<string> DoPedidoAsync(PedidoDeConcessao pedido, ILeitorDeUnidade unidades, CancellationToken cancellationToken)
    {
        if (pedido.UnidadeId is not { } unidadeId)
        {
            return Instituicao;
        }

        UnidadeView? unidade = await unidades.ObterPorIdAsync(unidadeId, cancellationToken).ConfigureAwait(false);

        return unidade?.Nome ?? Instituicao;
    }
}
