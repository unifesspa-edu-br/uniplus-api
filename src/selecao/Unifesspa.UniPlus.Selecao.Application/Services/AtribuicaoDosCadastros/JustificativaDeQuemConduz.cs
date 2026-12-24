namespace Unifesspa.UniPlus.Selecao.Application.Services.AtribuicaoDosCadastros;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>A justificativa que quem conduz a banca escreve ao decidir sobre os cadastros dela.</summary>
internal static class JustificativaDeQuemConduz
{
    // O tamanho é o do texto como foi digitado, com os espaços das pontas.
    internal static Result<TextoSensivel> Conferir(string? texto) =>
        texto?.Length <= TextoSensivel.TamanhoMaximoEmCaracteres && TextoSensivel.EhValido(texto)
            ? Result<TextoSensivel>.Success(TextoSensivel.Criar(texto))
            : Result<TextoSensivel>.Failure(AvaliacaoDaConvocacaoErrors.JustificativaInvalida());
}
