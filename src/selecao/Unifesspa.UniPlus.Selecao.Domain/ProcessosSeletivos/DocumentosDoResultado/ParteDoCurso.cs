namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;

/// <summary>As linhas de um curso que vão num arquivo. O curso que não foi dividido tem uma só parte.</summary>
/// <param name="Curso">O curso, com as linhas desta parte apenas.</param>
/// <param name="Numero">A partir de 1, até <paramref name="Total"/>.</param>
public sealed record ParteDoCurso<TLinha>(CursoNoAnexo<TLinha> Curso, int Numero, int Total);
