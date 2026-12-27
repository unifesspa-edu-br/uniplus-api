namespace Unifesspa.UniPlus.Selecao.Application.Queries.Recursos;

using Unifesspa.UniPlus.Application.Abstractions.Consultas;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;

/// <summary>O filtro da lista de julgamentos como chega no pedido.</summary>
public static class FiltroPedidoDeJulgamentos
{
    public static Result<SituacaoDoJulgamento?> Resolver(string? situacao)
    {
        Result<SituacaoDoJulgamento?> lida = FiltroPorCodigoPedido.Ler<SituacaoDoJulgamento>(
            situacao, JulgamentoDeRecursoErrors.FiltroDeSituacaoInvalido());
        return lida.IsFailure
            ? Result<SituacaoDoJulgamento?>.ValidationFailure([new FieldError("situacao", lida.Error!)])
            : lida;
    }
}
