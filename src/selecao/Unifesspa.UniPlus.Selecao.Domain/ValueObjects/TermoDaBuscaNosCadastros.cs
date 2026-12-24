namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>
/// O texto digitado para achar um cadastro da banca. Com algarismo, procura um trecho do número de inscrição; sem algarismo,
/// procura cada palavra no nome de exibição, em qualquer ordem, sem distinguir acento nem maiúscula.
/// </summary>
public sealed class TermoDaBuscaNosCadastros
{
    public const int ComprimentoMinimo = 3;

    public const int ComprimentoMaximo = 100;

    private readonly string _comparavel;

    private TermoDaBuscaNosCadastros(string comparavel) => _comparavel = comparavel;

    /// <summary>O trecho do número de inscrição procurado, ou nulo quando a busca é pelo nome.</summary>
    public string? TrechoDoNumero => _comparavel.Any(char.IsAsciiDigit) ? _comparavel : null;

    /// <summary>Confere o tamanho do texto, sem contar os espaços das pontas.</summary>
    public static Result<TermoDaBuscaNosCadastros> Criar(string? digitado)
    {
        string? comparavel = FormaParaComparacao.Termo(digitado);
        return comparavel is { Length: >= ComprimentoMinimo and <= ComprimentoMaximo }
            ? Result<TermoDaBuscaNosCadastros>.Success(new(comparavel))
            : Result<TermoDaBuscaNosCadastros>.Failure(new DomainError(
                AvaliacaoDaConvocacaoErrorCodes.TermoDaBuscaInvalido,
                $"Informe de {ComprimentoMinimo} a {ComprimentoMaximo} caracteres do nome ou do número de inscrição, sem contar os espaços das pontas."));
    }

    /// <summary>Se cada palavra procurada aparece no nome.</summary>
    public bool ApareceNoNome(string nome)
    {
        ArgumentNullException.ThrowIfNull(nome);
        string comparado = FormaParaComparacao.De(nome);
        return _comparavel.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
            .All(palavra => comparado.Contains(palavra, StringComparison.Ordinal));
    }

    // O texto pode ser o nome de uma pessoa e não vai a registro de execução.
    public override string ToString() => nameof(TermoDaBuscaNosCadastros);
}
