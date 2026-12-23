namespace Unifesspa.UniPlus.Selecao.Domain.Errors;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;

/// <summary>As recusas de quem quer assumir um cadastro da banca, com o texto que a pessoa lê.</summary>
public static class AvaliacaoDaConvocacaoErrors
{
    public static DomainError NaoEncontrada() =>
        new(AvaliacaoDaConvocacaoErrorCodes.NaoEncontrada, "O cadastro informado não foi encontrado nesta banca.");

    public static DomainError BancaNaoPermiteAssumir() =>
        new(BancaErrorCodes.NaoPermiteAssumir, "Nesta banca quem avalia não escolhe os cadastros. Peça a atribuição à presidência.");

    public static DomainError JaAtribuida() =>
        new(AvaliacaoDaConvocacaoErrorCodes.JaAtribuida, "Este cadastro já está com uma pessoa avaliadora. Atualize a lista.");

    public static DomainError LimiteAtingidoAoAssumir(int limite) =>
        new(AvaliacaoDaConvocacaoErrorCodes.LimiteAtingido, $"Nesta banca cada pessoa fica com no máximo {limite} {(limite == 1 ? "cadastro" : "cadastros")} em análise.");
}
