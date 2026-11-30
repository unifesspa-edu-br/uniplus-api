namespace Unifesspa.UniPlus.Regras.Formularios;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Errors;

/// <summary>
/// O tipo de campo segue o tipo do dado e a quantidade de valores do dado no catálogo, no processo e no modelo:
/// sim ou não em campo de sim/não, número em campo numérico, texto, data e endereço de resposta
/// única nos campos deles, e opção em seleção única ou múltipla conforme a quantidade — salvo
/// o município do Geo, de resposta única no campo de município.
/// </summary>
public static class CoerenciaDoCampo
{
    /// <summary>
    /// O único tipo de campo que o tipo do dado, a quantidade de valores e a fonte de valores do dado admitem;
    /// <see langword="null"/> quando nenhum admite — o campo de texto, de data e de endereço recolhe uma resposta só, e o
    /// município do Geo também.
    /// </summary>
    public static TipoDeCampo? TipoDeCampoDoDado(TipoDoDado tipo, QuantidadeDeValores quantidade, FonteValoresDado? fonteValores)
    {
        bool variosValores = quantidade == QuantidadeDeValores.VariosValores;
        bool municipio = fonteValores == FonteValoresDado.Municipios;
        return tipo switch
        {
            TipoDoDado.SimOuNao => TipoDeCampo.SimOuNao,
            TipoDoDado.Numerico => TipoDeCampo.Numero,
            TipoDoDado.Texto when !variosValores => TipoDeCampo.Texto,
            TipoDoDado.Data when !variosValores => TipoDeCampo.Data,
            TipoDoDado.Endereco when !variosValores => TipoDeCampo.Endereco,
            TipoDoDado.Opcao => TipoDaOpcao(municipio, variosValores),
            _ => null,
        };
    }

    /// <summary>
    /// A quantidade de valores que o tipo de campo recolhe: só a escolha múltipla recolhe vários. É a inversa de
    /// <see cref="TipoDeCampoDoDado"/> para o dado de opção, e a única que um operador de regra distingue.
    /// </summary>
    public static QuantidadeDeValores QuantidadeDoCampo(TipoDeCampo tipoDeCampo) =>
        tipoDeCampo == TipoDeCampo.EscolhaMultipla ? QuantidadeDeValores.VariosValores : QuantidadeDeValores.ValorUnico;

    private static TipoDeCampo? TipoDaOpcao(bool municipio, bool variosValores) => (municipio, variosValores) switch
    {
        (true, true) => null,
        (true, false) => TipoDeCampo.Municipio,
        (false, true) => TipoDeCampo.EscolhaMultipla,
        (false, false) => TipoDeCampo.EscolhaUnica,
    };

    /// <summary>Recusa o tipo de campo diferente do que o dado admite (<see cref="TipoDeCampoDoDado"/>).</summary>
    public static DomainError? Validar(
        string dadoCodigo, TipoDeCampo tipoDeCampo, TipoDoDado tipo, QuantidadeDeValores quantidade, FonteValoresDado? fonteValores) =>
        TipoDeCampoDoDado(tipo, quantidade, fonteValores) == tipoDeCampo
            ? null
            : new DomainError(
                ItemFormularioErrorCodes.TipoDeCampoIncoerenteComDominio,
                $"O tipo de campo '{tipoDeCampo.Codigo()}' não é coerente com o tipo do dado '{tipo.Codigo()}', a quantidade de valores '{quantidade.Codigo()}' e a fonte de valores '{fonteValores?.Codigo() ?? "nenhuma"}' do dado '{dadoCodigo}'.");
}
