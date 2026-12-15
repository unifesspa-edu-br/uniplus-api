namespace Unifesspa.UniPlus.Regras.Conferencia;

/// <summary>Forma do texto de um item de conferência.</summary>
public static class TextoDoItemDeConferencia
{
    public const int ComprimentoMaximo = 500;
    public static bool Informado(string? texto) => !string.IsNullOrWhiteSpace(texto);
    public static bool DentroDoLimite(string? texto) => texto is not null && texto.Length <= ComprimentoMaximo;
}
