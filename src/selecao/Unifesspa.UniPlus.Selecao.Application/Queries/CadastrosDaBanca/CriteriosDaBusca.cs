namespace Unifesspa.UniPlus.Selecao.Application.Queries.CadastrosDaBanca;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>O texto e os filtros do pedido de busca, conferidos.</summary>
internal sealed record CriteriosDaBusca(TermoDaBuscaNosCadastros Termo, FiltroDeCadastros Filtro)
{
    /// <summary>As recusas do texto e dos filtros saem juntas.</summary>
    internal static Result<CriteriosDaBusca> De(PedidoDeBuscaNosCadastros pedido)
    {
        Result<TermoDaBuscaNosCadastros> termo = TermoDaBuscaNosCadastros.Criar(pedido.Termo);
        Result<FiltroDeCadastros> filtro = FiltroPedidoDeCadastros.ResolverDoCorpo(pedido.Situacao, pedido.Modalidade, pedido.ChamadaId);
        FieldError[] recusas = [.. termo.Errors.Select(static recusa => new FieldError("termo", recusa.Error)), .. filtro.Errors];
        return recusas.Length == 0
            ? Result<CriteriosDaBusca>.Success(new(termo.Value!, filtro.Value!))
            : Result<CriteriosDaBusca>.ValidationFailure(recusas);
    }
}
