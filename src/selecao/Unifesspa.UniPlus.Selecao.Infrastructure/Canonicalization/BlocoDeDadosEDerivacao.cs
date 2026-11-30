namespace Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// O que o envelope declara sobre dados coletados, grupos e derivação, já reidratado e pronto para
/// a conferência de coerência do bloco.
/// </summary>
/// <param name="Dados">Os dados coletados fora de grupo.</param>
/// <param name="Grupos">Os grupos de coleta, com seus campos.</param>
/// <param name="RegrasDerivacao">As regras de derivação configuradas por dado.</param>
/// <param name="VersaoInterpretador">A versão da semântica do motor de derivação com que o envelope foi congelado.</param>
internal sealed record BlocoDeDadosEDerivacao(
    IReadOnlyList<DadoColetado> Dados,
    IReadOnlyList<GrupoColetado> Grupos,
    IReadOnlyList<ConfiguracaoDerivacaoDado> RegrasDerivacao,
    string VersaoInterpretador);
