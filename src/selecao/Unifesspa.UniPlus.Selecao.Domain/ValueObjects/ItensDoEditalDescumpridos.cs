namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>Os itens do edital que a banca aponta como descumpridos, como «3.8» ou «9.2.1», na ordem em que foram informados. Pode não haver nenhum.</summary>
public sealed class ItensDoEditalDescumpridos
{
    public const int TamanhoMaximoDoItem = 20;

    internal const string Campo = "itensDescumpridos";

    private ItensDoEditalDescumpridos(IReadOnlyList<string> itens) => Itens = itens;

    public static ItensDoEditalDescumpridos Nenhum { get; } = new([]);

    public IReadOnlyList<string> Itens { get; }

    /// <param name="informados">Os itens como foram digitados; nula ou vazia quando não há nenhum. Os espaços das pontas são retirados antes de conferir.</param>
    /// <returns>Os itens, ou uma recusa para cada posição com item vazio, longo demais ou igual a um anterior. A recusa não repete o que foi digitado.</returns>
    public static Result<ItensDoEditalDescumpridos> Criar(IReadOnlyList<string?>? informados)
    {
        string[] itens = [.. (informados ?? []).Select(static item => item?.Trim() ?? string.Empty)];
        HashSet<string> vistos = new(StringComparer.Ordinal);
        List<FieldError> recusas = [];
        for (int i = 0; i < itens.Length; i++)
            if (!TemConteudoValido(itens[i]) || !vistos.Add(itens[i]))
                recusas.Add(RecusaDaPosicao(i));
        return recusas.Count > 0
            ? Result<ItensDoEditalDescumpridos>.ValidationFailure(recusas)
            : Result<ItensDoEditalDescumpridos>.Success(new(Array.AsReadOnly(itens)));
    }

    public override string ToString() => nameof(ItensDoEditalDescumpridos);

    // O PostgreSQL não grava o caractere nulo em texto.
    private static bool TemConteudoValido(string item) => item.Length is > 0 and <= TamanhoMaximoDoItem && !item.Contains('\0', StringComparison.Ordinal);

    private static FieldError RecusaDaPosicao(int posicao) => new($"{Campo}[{posicao}]", new DomainError(
        ParecerDaClassificacaoErrorCodes.ItensDescumpridosInvalidos, $"Cada item tem de 1 a {TamanhoMaximoDoItem} caracteres e não se repete."));
}
