namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;

using Unifesspa.UniPlus.Kernel.Domain.OfertasDeCurso;

/// <summary>Um curso num anexo, com as linhas dele; o curso sem linhas aparece vazio.</summary>
public sealed record CursoNoAnexo<TLinha>(Guid OfertaCursoOrigemId, CopiaDaOfertaDeCurso Curso, IReadOnlyList<TLinha> Linhas);
