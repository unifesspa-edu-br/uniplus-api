namespace Unifesspa.UniPlus.Selecao.API.Http;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Exige o <c>If-Match</c> do cadastro aberto para análise (<see cref="ExigeOIfMatchAttribute"/>).</summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class ExigeOIfMatchDaAvaliacaoAttribute : ExigeOIfMatchAttribute
{
    private protected override Result<PrecondicaoIfMatch> Exigir(string? ifMatch) => PrecondicaoDaAvaliacao.Exigir(ifMatch);
}
