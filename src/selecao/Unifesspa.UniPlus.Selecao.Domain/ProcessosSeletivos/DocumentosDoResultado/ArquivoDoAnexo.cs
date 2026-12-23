namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;

/// <summary>Um dos arquivos em que um anexo sai.</summary>
/// <param name="Numero">A partir de 1, até <paramref name="Total"/>.</param>
public sealed record ArquivoDoAnexo<TLinha>(int Numero, int Total, IReadOnlyList<ParteDoCurso<TLinha>> Partes);
