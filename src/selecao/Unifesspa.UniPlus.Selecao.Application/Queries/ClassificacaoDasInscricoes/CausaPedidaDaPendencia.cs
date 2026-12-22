namespace Unifesspa.UniPlus.Selecao.Application.Queries.ClassificacaoDasInscricoes;

using Unifesspa.UniPlus.Application.Abstractions.Consultas;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>A causa que a consulta de pendências pediu, obrigatória.</summary>
public static class CausaPedidaDaPendencia
{
    public static Result<CausaDaPendenciaDoCalculo> Ler(string? codigo)
    {
        DomainError recusa = new(CalculoDaClassificacaoErrorCodes.CausaDaPendenciaInvalida, "Informe a causa da pendência com um dos códigos publicados.");
        Result<CausaDaPendenciaDoCalculo?> lida = FiltroPorCodigoPedido.Ler<CausaDaPendenciaDoCalculo>(codigo, recusa);
        return lida is { IsSuccess: true, Value: { } causa }
            ? Result<CausaDaPendenciaDoCalculo>.Success(causa)
            : Result<CausaDaPendenciaDoCalculo>.ValidationFailure([new("causa", recusa)]);
    }
}
