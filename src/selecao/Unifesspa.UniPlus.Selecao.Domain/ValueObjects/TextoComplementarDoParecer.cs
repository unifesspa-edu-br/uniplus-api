namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>O que se confere no texto complementar de um parecer da banca antes de cifrá-lo.</summary>
public static class TextoComplementarDoParecer
{
    internal const string Campo = "textoComplementar";

    /// <returns>A recusa do texto vazio ou longo demais; nula quando o texto serve ou não foi informado.</returns>
    public static FieldError? RecusaDoConteudo(string? texto) =>
        texto is null || (texto.Length <= TextoSensivel.TamanhoMaximoEmCaracteres && TextoSensivel.EhValido(texto))
            ? null
            : new(Campo, new DomainError(ParecerDaInscricaoErrorCodes.TextoInvalido, "O texto complementar está vazio ou acima do tamanho permitido."));
}
