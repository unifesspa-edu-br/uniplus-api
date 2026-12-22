namespace Unifesspa.UniPlus.Ingresso.Domain.ValueObjects;

using Errors;

using Unifesspa.UniPlus.Kernel.Results;

/// <summary>A lista de uma chamada: ao menos uma pessoa, cada inscrição uma só vez e posições a partir de 1.</summary>
public sealed class ListaDeConvocados
{
    private ListaDeConvocados(IReadOnlyList<ConvocadoInformado> convocados) => Convocados = convocados;

    public IReadOnlyList<ConvocadoInformado> Convocados { get; }

    public static Result<ListaDeConvocados> Criar(IReadOnlyList<ConvocadoInformado> convocados)
    {
        ArgumentNullException.ThrowIfNull(convocados);
        List<FieldError> recusas = [.. RecusasDaListaVazia(convocados), .. RecusasDasRepetidas(convocados), .. RecusasDasPosicoes(convocados)];

        return recusas.Count > 0
            ? Result<ListaDeConvocados>.ValidationFailure(recusas)
            : Result<ListaDeConvocados>.Success(new ListaDeConvocados([.. convocados]));
    }

    private static IEnumerable<FieldError> RecusasDaListaVazia(IReadOnlyList<ConvocadoInformado> convocados) =>
        convocados.Count == 0
            ? [new FieldError("convocados", new DomainError(ChamadaErrorCodes.ListaVazia, "Informe ao menos uma inscrição convocada."))]
            : [];

    private static IEnumerable<FieldError> RecusasDasRepetidas(IReadOnlyList<ConvocadoInformado> convocados)
    {
        HashSet<string> vistas = new(StringComparer.Ordinal);
        for (int indice = 0; indice < convocados.Count; indice++)
        {
            if (convocados[indice].NumeroInscricao is { } numero && !vistas.Add(numero))
            {
                yield return new FieldError($"convocados[{indice}].numeroInscricao", new DomainError(
                    ConvocacaoErrorCodes.InscricaoRepetida, "Cada inscrição aparece uma só vez na chamada."));
            }
        }
    }

    private static IEnumerable<FieldError> RecusasDasPosicoes(IReadOnlyList<ConvocadoInformado> convocados) =>
        convocados
            .Select((convocado, indice) => (convocado.Posicao, indice))
            .Where(item => item.Posicao < 1)
            .Select(item => new FieldError($"convocados[{item.indice}].posicao", new DomainError(
                ConvocacaoErrorCodes.PosicaoInvalida, "A posição da pessoa convocada começa em 1.")));
}
