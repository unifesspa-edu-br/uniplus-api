namespace Unifesspa.UniPlus.Regras.Formularios;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;

/// <summary>
/// Como um dado que o formulário cita sem perguntar se apresenta ao candidato: o nome do dado no
/// catálogo e o tipo de campo que o domínio dele admite. Nulo o tipo quando o catálogo não admite
/// nenhum (<see cref="CoerenciaDoCampo.TipoDoDado"/>).
/// </summary>
public sealed record ApresentacaoDoDado(string DadoCodigo, string Rotulo, TipoDeCampo? TipoDeCampo)
{
    /// <summary>A apresentação a partir do tipo do dado, da quantidade de valores e da fonte do catálogo.</summary>
    public static ApresentacaoDoDado DoCatalogo(string dadoCodigo, string nome, TipoDoDado tipo, QuantidadeDeValores quantidade, FonteValoresDado? fonteValores) =>
        new(dadoCodigo, nome, CoerenciaDoCampo.TipoDeCampoDoDado(tipo, quantidade, fonteValores));
}
