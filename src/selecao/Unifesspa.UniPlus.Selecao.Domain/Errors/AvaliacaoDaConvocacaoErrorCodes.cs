namespace Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>Códigos de erro da avaliação que a banca faz de uma convocação.</summary>
public static class AvaliacaoDaConvocacaoErrorCodes
{
    /// <summary>O cadastro já está com uma pessoa avaliadora.</summary>
    public const string JaAtribuida = "AvaliacaoDaConvocacao.JaAtribuida";

    /// <summary>O cadastro não existe ou não é da banca informada.</summary>
    public const string NaoEncontrada = "AvaliacaoDaConvocacao.NaoEncontrada";

    /// <summary>A pessoa já tem a quantidade de cadastros que a banca permite.</summary>
    public const string LimiteAtingido = "AvaliacaoDaConvocacao.LimiteAtingido";
}
