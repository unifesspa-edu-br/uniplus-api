namespace Unifesspa.UniPlus.Configuracao.Application.Commands;

using Unifesspa.UniPlus.Kernel.Results;

internal static class RecusasDoCadastro
{
    public static async Task<FieldError[]> RepetidosAsync(IReadOnlyList<FieldError> deCampo, params ValorUnico[] valores)
    {
        List<FieldError> repetidos = [];
        foreach (ValorUnico valor in valores.Where(valor => !deCampo.Any(erro => erro.Field == valor.SeRepetido.Field)))
        {
            bool repetido = await valor.RepeteOutroRegistroAsync().ConfigureAwait(false);
            if (repetido)
                repetidos.Add(valor.SeRepetido);
        }

        return [.. repetidos];
    }

    public static Result RegistroNaoEncontrado(IReadOnlyList<FieldError> deCampo, DomainError naoEncontrado) =>
        Result.ValidationFailure([.. deCampo, new FieldError(null, naoEncontrado)]);

    public static IReadOnlyList<FieldError> Juntar(IReadOnlyList<FieldError> deCampo, IReadOnlyList<FieldError> doCadastro) =>
        [.. deCampo, .. doCadastro];
}
