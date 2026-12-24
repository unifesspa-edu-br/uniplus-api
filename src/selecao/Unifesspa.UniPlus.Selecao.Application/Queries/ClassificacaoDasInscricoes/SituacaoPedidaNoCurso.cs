namespace Unifesspa.UniPlus.Selecao.Application.Queries.ClassificacaoDasInscricoes;

using Unifesspa.UniPlus.Application.Abstractions.Consultas;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>A situação que a consulta das pessoas de um curso pediu; sem ela, a consulta traz todas.</summary>
public static class SituacaoPedidaNoCurso
{
    public static Result<SituacaoNoCurso?> Ler(string? codigo)
    {
        DomainError recusa = new(CalculoDaClassificacaoErrorCodes.SituacaoNoCursoInvalida, "Informe a situação com um dos códigos publicados.");
        Result<SituacaoNoCurso?> lida = FiltroPorCodigoPedido.Ler<SituacaoNoCurso>(codigo, recusa);
        return lida.IsSuccess ? lida : Result<SituacaoNoCurso?>.ValidationFailure([new("situacao", recusa)]);
    }
}
