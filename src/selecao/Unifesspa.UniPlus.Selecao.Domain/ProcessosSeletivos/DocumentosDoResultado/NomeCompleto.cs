namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;

/// <summary>As listas trazem o nome de exibição inteiro.</summary>
public sealed record NomeCompleto : FormaDoNomePublico
{
    internal override string? NomePublico(string? nomeDeExibicao) => Exigir(nomeDeExibicao);
}
