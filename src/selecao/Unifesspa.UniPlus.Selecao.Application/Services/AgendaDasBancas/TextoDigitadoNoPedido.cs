namespace Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>As recusas de um texto que a pessoa digita e que é guardado cifrado, sem consultar o banco.</summary>
internal static class TextoDigitadoNoPedido
{
    /// <param name="texto">O texto do pedido.</param>
    /// <param name="campo">O campo do pedido.</param>
    /// <param name="nome">O nome do texto com o artigo, como em «a justificativa».</param>
    internal static IEnumerable<FieldError> Recusas(string? texto, string campo, string nome)
    {
        // O tamanho é o do texto como foi digitado, com os espaços das pontas.
        if (texto?.Length > TextoSensivel.TamanhoMaximoEmCaracteres)
        {
            yield return new(campo, new DomainError(CodigosDeValidacao.Tamanho,
                $"Informe {nome} com até {TextoSensivel.TamanhoMaximoEmCaracteres} caracteres."));
        }
        else if (!string.IsNullOrWhiteSpace(texto) && !TextoSensivel.EhValido(texto))
        {
            yield return new(campo, new DomainError(CodigosDeValidacao.Formato,
                $"{char.ToUpperInvariant(nome[0])}{nome[1..]} tem um caractere invisível que não é aceito. Apague o trecho e digite de novo."));
        }
    }
}
