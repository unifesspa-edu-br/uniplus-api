namespace Unifesspa.UniPlus.Ingresso.TestSupport.Cenarios;

using Unifesspa.UniPlus.Kernel.Domain.OfertasDeCurso;

public sealed class CopiaDaOfertaDeCursoDeTeste
{
    public string Codigo { get; init; } = "ENGENHARIA_CIVIL_MARABA";

    public CopiaDaOfertaDeCurso Construir() => CopiaDaOfertaDeCurso.Criar(
        Codigo, "Engenharia Civil", "Bacharelado", "Unidade de Marabá", "Marabá", "REGULAR", ["MATUTINO"]).Value ?? throw new InvalidOperationException("Não foi possível construir a oferta de teste.");
}
