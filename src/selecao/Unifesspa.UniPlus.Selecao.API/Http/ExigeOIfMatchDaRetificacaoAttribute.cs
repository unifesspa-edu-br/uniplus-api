namespace Unifesspa.UniPlus.Selecao.API.Http;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Exige o <c>If-Match</c> da retificação (<see cref="ExigeOIfMatchAttribute"/>).</summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class ExigeOIfMatchDaRetificacaoAttribute : ExigeOIfMatchAttribute
{
    private protected override Result<PrecondicaoIfMatch> Exigir(string? ifMatch) => PrecondicaoDaRetificacao.Exigir(ifMatch);
}
