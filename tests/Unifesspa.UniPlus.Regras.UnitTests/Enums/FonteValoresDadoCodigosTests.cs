namespace Unifesspa.UniPlus.Regras.UnitTests.Enums;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;

public sealed class FonteValoresDadoCodigosTests
{
    [Fact(DisplayName = "Cada fonte dos valores tem o código e o rótulo do contrato")]
    public void FonteValoresDado_CadaValor_TemCodigoERotuloDeclarados() =>
        Enum.GetValues<FonteValoresDado>()
            .ToDictionary(static valor => valor, static valor => (valor.Codigo(), valor.Rotulo()))
            .Should().Equal(new Dictionary<FonteValoresDado, (string, string)>
            {
                [FonteValoresDado.Catalogo] = ("CATALOGO", "Catálogo"),
                [FonteValoresDado.OpcoesDoProcesso] = ("OPCOES_DO_PROCESSO", "Opções do processo"),
                [FonteValoresDado.Modalidade] = ("MODALIDADE", "Modalidades do processo"),
                [FonteValoresDado.MunicipiosDoFada] = ("MUNICIPIOS_DO_FADA", "Municípios do Fator de Atenuação das Desigualdades de Acesso (FADA)"),
                [FonteValoresDado.UnidadesFederativas] = ("UNIDADES_FEDERATIVAS", "Unidades federativas"),
                [FonteValoresDado.Municipios] = ("MUNICIPIOS", "Municípios"),
                [FonteValoresDado.TiposDeDeficiencia] = ("TIPOS_DE_DEFICIENCIA", "Tipos de deficiência"),
                [FonteValoresDado.MunicipiosProvaPresencial] = ("MUNICIPIOS_PROVA_PRESENCIAL", "Municípios da prova presencial"),
            });

    [Fact(DisplayName = "As fontes dos valores seguem a ordem de exibição e o código antigo ou desconhecido não é encontrado")]
    public void FonteValoresDado_Catalogo_SegueAOrdemDeDeclaracaoERecusaCodigoDesconhecido()
    {
        CatalogoDe<FonteValoresDado>.Valores().Should().Equal(
            FonteValoresDado.Catalogo,
            FonteValoresDado.OpcoesDoProcesso,
            FonteValoresDado.Modalidade,
            FonteValoresDado.MunicipiosDoFada,
            FonteValoresDado.UnidadesFederativas,
            FonteValoresDado.Municipios,
            FonteValoresDado.TiposDeDeficiencia,
            FonteValoresDado.MunicipiosProvaPresencial);
        CatalogoDe<FonteValoresDado>.TentarObter("GLOBAL", out _).Should().BeFalse();
        CatalogoDe<FonteValoresDado>.TentarObter("GEO_UF", out _).Should().BeFalse();
        CatalogoDe<FonteValoresDado>.TentarObter("catalogo", out _).Should().BeFalse();
        CatalogoDe<FonteValoresDado>.TentarObter(null, out _).Should().BeFalse();
    }
}
