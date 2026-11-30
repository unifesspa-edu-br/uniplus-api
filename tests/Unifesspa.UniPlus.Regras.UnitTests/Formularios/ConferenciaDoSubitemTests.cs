namespace Unifesspa.UniPlus.Regras.UnitTests.Formularios;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Regras.Formularios;

/// <summary>
/// O campo do grupo repetível coleta só dado declarado de membro, e o item comum nunca coleta dado
/// de membro (UNI-REQ-0146).
/// </summary>
public sealed class ConferenciaDoSubitemTests
{
    [Theory]
    [InlineData(OrigemDado.Declarado, EscopoDado.MembroGrupo, "CAMPO_FORMULARIO:PARENTESCO_MEMBRO_FAMILIA", null)]
    [InlineData(OrigemDado.Declarado, EscopoDado.Candidato, "CAMPO_FORMULARIO:PARENTESCO_MEMBRO_FAMILIA", ItemFormularioErrorCodes.DadoNaoColetavel)]
    [InlineData(OrigemDado.Calculado, EscopoDado.MembroGrupo, "REGRA_DE_CALCULO:PARENTESCO_MEMBRO_FAMILIA", ItemFormularioErrorCodes.DadoNaoColetavel)]
    public void DadoDoSubitem_SoAceitaDadoDeclaradoDeMembro(OrigemDado origem, EscopoDado escopo, string binding, string? esperado)
    {
        Dictionary<string, DadoDoCatalogo> catalogo = Catalogo(origem, escopo, binding);

        ConferenciaNoCatalogo.DadoDoSubitem("PARENTESCO_MEMBRO_FAMILIA", catalogo)?.Code.Should().Be(esperado);
        (ConferenciaNoCatalogo.DadoDoSubitem("PARENTESCO_MEMBRO_FAMILIA", catalogo) is null).Should().Be(esperado is null);
    }

    [Fact]
    public void DadoDoItem_DadoDeMembro_NaoEhColetavel()
    {
        ConferenciaNoCatalogo.DadoDoItem("PARENTESCO_MEMBRO_FAMILIA", Catalogo(OrigemDado.Declarado, EscopoDado.MembroGrupo, "CAMPO_FORMULARIO:PARENTESCO_MEMBRO_FAMILIA"))!.Code
            .Should().Be(ItemFormularioErrorCodes.DadoNaoColetavel);
    }

    private static Dictionary<string, DadoDoCatalogo> Catalogo(OrigemDado origem, EscopoDado escopo, string binding) =>
        new(StringComparer.Ordinal)
        {
            ["PARENTESCO_MEMBRO_FAMILIA"] = new("PARENTESCO_MEMBRO_FAMILIA", "Parentesco", TipoDoDado.Opcao, QuantidadeDeValores.ValorUnico, origem, binding, FonteValoresDado.Catalogo, escopo, Ativo: true, [], ProtecaoAprovada: true),
        };
}
