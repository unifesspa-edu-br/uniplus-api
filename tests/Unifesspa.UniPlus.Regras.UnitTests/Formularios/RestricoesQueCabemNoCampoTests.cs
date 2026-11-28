namespace Unifesspa.UniPlus.Regras.UnitTests.Formularios;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;

/// <summary>Os tipos de restrição que o administrador pode declarar em cada tipo de campo.</summary>
public sealed class RestricoesQueCabemNoCampoTests
{
    [Fact(DisplayName = "O formato de texto não se declara no item")]
    public void EhDeclaravel_FormatoTexto_Nao() =>
        RestricoesDeValor.EhDeclaravel(TipoRestricaoValor.FormatoTexto).Should().BeFalse();

    [Fact(DisplayName = "Todo tipo de campo tem seu conjunto e nenhum inclui o formato de texto")]
    public void RestricoesQueCabemNoCampo_CadaTipoDeCampo_NuncaIncluiFormatoTexto()
    {
        foreach (TipoDeCampo campo in Enum.GetValues<TipoDeCampo>())
        {
            FormaDoItem.RestricoesQueCabemNoCampo(campo).Should().NotContain(TipoRestricaoValor.FormatoTexto);
        }
    }

    [Fact(DisplayName = "A escolha única e a múltipla aceitam as duas restrições de opções, na ordem do enum")]
    public void RestricoesQueCabemNoCampo_Escolha_OpcoesNaOrdemDoEnum() =>
        FormaDoItem.RestricoesQueCabemNoCampo(TipoDeCampo.EscolhaMultipla)
            .Should().Equal(TipoRestricaoValor.OpcoesPermitidas, TipoRestricaoValor.OpcoesDasRespostas);
}
