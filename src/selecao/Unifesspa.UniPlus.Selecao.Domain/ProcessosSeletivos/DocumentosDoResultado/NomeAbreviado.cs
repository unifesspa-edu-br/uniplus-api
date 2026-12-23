namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;

/// <summary>As listas trazem o nome de exibição abreviado pela regra que a versão publicada congelou.</summary>
public sealed record NomeAbreviado(string Regra) : FormaDoNomePublico
{
    internal override string? NomePublico(string? nomeDeExibicao)
    {
        Result<string> abreviado = RegrasDeNomeAbreviado.Abreviar(Regra, Exigir(nomeDeExibicao));
        return abreviado.IsSuccess
            ? abreviado.Value
            : throw new ArgumentException("A regra de abreviação do nome não é conhecida.", nameof(nomeDeExibicao));
    }
}
