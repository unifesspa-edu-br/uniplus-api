namespace Unifesspa.UniPlus.Verificador.Contratos;

/// <summary>
/// O arquivo original com que o arquivo enviado tem de começar, byte a byte, seguido de um acréscimo.
/// </summary>
/// <param name="TamanhoBytes">O tamanho do original.</param>
/// <param name="HashSha256">O SHA-256 do original, em hexadecimal minúsculo.</param>
public sealed record InicioEsperado(long TamanhoBytes, string HashSha256);
