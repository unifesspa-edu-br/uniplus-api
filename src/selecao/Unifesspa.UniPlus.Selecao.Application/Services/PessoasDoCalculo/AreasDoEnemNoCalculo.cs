namespace Unifesspa.UniPlus.Selecao.Application.Services.PessoasDoCalculo;

using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>As áreas do ENEM com o nome que o edital lido pelo cálculo dá a cada uma.</summary>
internal static class AreasDoEnemNoCalculo
{
    /// <param name="avaliacao">A da versão publicada que o cálculo leu.</param>
    internal static AreaDoEnemNoCalculoDto Da(string codigo, AvaliacaoDeclarada avaliacao) => new(codigo, avaliacao.Classificacao!.QuadroPesoAreaEnem
        .SelectMany(static grupo => grupo.Areas).First(area => string.Equals(area.Codigo, codigo, StringComparison.Ordinal)).Rotulo);
}
