namespace Unifesspa.UniPlus.Configuracao.Application.Commands.Predicados;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Regras.ValueObjects;

/// <summary>
/// Monta o predicado da entrada: o OU de cláusulas, cada uma o E de condições. A lista nula ou vazia
/// é o predicado sem cláusula; a cláusula vazia e a condição nula são recusadas. As recusas de todas as
/// cláusulas e condições saem acumuladas, cada uma no seu caminho <c>[cláusula][condição].campo</c>.
/// </summary>
internal static class MontagemDoPredicado
{
    public static Result<PredicadoDnf> Montar(
        IReadOnlyList<IReadOnlyList<CondicaoDoPredicadoInput>>? quando,
        DomainError condicaoNula)
    {
        PredicadoLido lido = Ler(quando, condicaoNula);
        if (lido.Recusas.Count > 0)
        {
            return Result<PredicadoDnf>.ValidationFailure(lido.Recusas);
        }

        return Result<PredicadoDnf>.Success(lido.Completo ?? PredicadoDnf.SemClausula);
    }

    public static PredicadoLido Ler(IReadOnlyList<IReadOnlyList<CondicaoDoPredicadoInput>>? quando, DomainError condicaoNula)
    {
        PredicadoLido lido = EntradaDeRegras.LerPredicado(Entrada(quando));
        return lido with { Recusas = [.. lido.Recusas.Select(recusa => TraduzirCondicaoNula(recusa, condicaoNula))] };
    }

    private static FieldError TraduzirCondicaoNula(FieldError recusa, DomainError condicaoNula) =>
        recusa.Error.Code == PredicadoDnfErrorCodes.CondicaoNula ? recusa with { Error = condicaoNula } : recusa;

    private static IReadOnlyList<IReadOnlyList<CondicaoPrecondicaoInput?>?> Entrada(
        IReadOnlyList<IReadOnlyList<CondicaoDoPredicadoInput>>? quando) =>
        [.. (quando ?? []).Select(static clausula => (IReadOnlyList<CondicaoPrecondicaoInput?>?)
            [.. (clausula ?? []).Select(static condicao => condicao is null ? null : new CondicaoPrecondicaoInput(condicao.Dado, condicao.Operador, condicao.Valor))])];
}
