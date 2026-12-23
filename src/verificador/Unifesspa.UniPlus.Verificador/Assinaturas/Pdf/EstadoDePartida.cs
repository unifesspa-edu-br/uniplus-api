namespace Unifesspa.UniPlus.Verificador.Assinaturas.Pdf;

/// <summary>O fim do PDF gerado, ou da revisão anterior: é dele que a revisão seguinte precisa partir.</summary>
/// <param name="Startxref">A posição da tabela de referências que o fim do arquivo aponta.</param>
public sealed record EstadoDePartida(int Startxref, DadosDoTrailer Trailer);
