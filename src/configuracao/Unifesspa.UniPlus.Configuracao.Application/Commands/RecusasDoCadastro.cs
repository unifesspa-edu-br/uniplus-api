namespace Unifesspa.UniPlus.Configuracao.Application.Commands;

using Unifesspa.UniPlus.Kernel.Results;

internal static class RecusasDoCadastro
{
    public static async Task<FieldError[]> RepetidosAsync(IReadOnlyList<FieldError> deCampo, params ValorUnico[] valores)
    {
        List<FieldError> repetidos = [];
        foreach (ValorUnico valor in valores)
        {
            if (valor.Informado is not null && !string.Equals(valor.Informado, valor.Gravado, StringComparison.Ordinal)
                && !deCampo.Any(erro => erro.Field == valor.SeRepetido.Field)
                && await valor.ExisteEmOutroRegistro(valor.Informado).ConfigureAwait(false))
                repetidos.Add(valor.SeRepetido);
        }

        return [.. repetidos];
    }

    public static Result RegistroNaoEncontrado(IReadOnlyList<FieldError> deCampo, DomainError naoEncontrado) =>
        deCampo.Count > 0 ? Result.ValidationFailure(deCampo) : Result.Failure(naoEncontrado);

    public static IReadOnlyList<FieldError> Juntar(IReadOnlyList<FieldError> deCampo, IReadOnlyList<FieldError> doCadastro) =>
        deCampo.Count == 0 && doCadastro.Count == 1
            ? [doCadastro[0] with { Field = null }]
            : [.. deCampo, .. doCadastro];
}
