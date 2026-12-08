namespace Unifesspa.UniPlus.Regras.Formularios;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Regras.ValueObjects;

/// <summary>
/// A leitura do predicado e da obrigatoriedade que chegam pelo formulário portável. Os campos das recusas são
/// relativos ao que foi lido: quem chama junta o caminho do elemento.
/// </summary>
internal static class RegrasDoPortavel
{
    /// <summary>O predicado do fio: nulo é sem condição, e a lista vazia é o predicado sem cláusula.</summary>
    internal static Result<PredicadoDnf?> Predicado(IReadOnlyList<IReadOnlyList<CondicaoPrecondicaoInput>>? clausulas)
    {
        if (clausulas is { Count: 0 })
        {
            Result<PredicadoDnf> semClausula = PredicadoDnf.CriarDeCondicoesAgrupadas([]);
            return Result<PredicadoDnf?>.Success(semClausula.Value);
        }

        return EntradaDeRegras.Predicado(clausulas);
    }

    /// <summary>A obrigatoriedade lida e todas as recusas da condição e do tipo.</summary>
    internal static Result<Obrigatoriedade> Obrigatoriedade(ObrigatoriedadeInput? obrigatoriedade)
    {
        PredicadoLido lido = EntradaDeRegras.LerPredicado(obrigatoriedade?.Predicado);
        List<FieldError> recusas = [.. lido.Recusas.Select(e => e.NoCaminhoDoItem("predicado"))];
        if (!EntradaDeRegras.ObrigatoriedadeTemFormaValida(obrigatoriedade?.Tipo, obrigatoriedade?.Predicado is not null))
        {
            recusas.Add(new FieldError(null, new DomainError(FormularioPortavelErrorCodes.ObrigatoriedadeInvalida,
                "A obrigatoriedade é SEMPRE ou NUNCA sem predicado, ou QUANDO com ele.")));
        }

        return recusas.Count > 0
            ? Result<Obrigatoriedade>.ValidationFailure(recusas)
            : Result<Obrigatoriedade>.Success(EntradaDeRegras.Obrigatoriedade(obrigatoriedade?.Tipo, Predicado(obrigatoriedade?.Predicado).Value)!);
    }
}
