namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Contratos;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.TestSupport;

public sealed class PrecisaoDoEsquemaTests
{
    [Theory]
    [InlineData("etapas.schema.json", "/properties/peso", "etapas_processo", "peso")]
    [InlineData("etapas.schema.json", "/properties/notaMinima", "etapas_processo", "nota_minima")]
    [InlineData("etapas.schema.json", "/properties/notaMaxima", "etapas_processo", "nota_maxima")]
    [InlineData("etapas.schema.json", "/properties/passoDoLancamento", "etapas_processo", "passo_do_lancamento")]
    [InlineData("etapas.schema.json", "/$defs/itemDeAvaliacao/properties/pontuacaoMaxima", "itens_de_avaliacao_da_etapa", "pontuacao_maxima")]
    [InlineData("comuns.schema.json", "/$defs/propriedadesDoRecurso/properties/prazoValor", "recursos_configurados_da_etapa", "prazo_valor")]
    [InlineData("comuns.schema.json", "/$defs/propriedadesDoRecurso/properties/prazoSegundaInstanciaValor", "recursos_configurados_da_etapa", "prazo_segunda_instancia_valor")]
    [InlineData("comuns.schema.json", "/$defs/propriedadesDoRecurso/properties/prazoValor", "recursos_configurados_da_fase", "prazo_valor")]
    [InlineData("comuns.schema.json", "/$defs/propriedadesDoRecurso/properties/prazoSegundaInstanciaValor", "recursos_configurados_da_fase", "prazo_segunda_instancia_valor")]
    public void Numero_LimitesDoEsquema_ConferemComDominioEColuna(string arquivo, string caminho, string tabela, string coluna)
    {
        ArgumentNullException.ThrowIfNull(caminho);
        JsonNode esquema = LeituraDoEsquemaDeTeste.LerCampo(arquivo, caminho);
        esquema = DefinicaoDoDecimal(esquema);
        IProperty propriedade = ModeloDaSelecao.PropriedadeDaColuna(tabela, coluna);
        int digitos = PrecisaoDecimal.DigitosDeEtapaEPrazo;
        int casas = PrecisaoDecimal.CasasDeEtapaEPrazo;
        decimal maximo = decimal.Parse($"{new string('9', digitos - casas)}.{new string('9', casas)}", System.Globalization.CultureInfo.InvariantCulture);
        propriedade.GetPrecision().Should().Be(digitos);
        propriedade.GetScale().Should().Be(casas);
        esquema["maximum"]!.GetValue<decimal>().Should().Be(maximo);
        esquema["multipleOf"]!.GetValue<decimal>().Should().Be(1m / (decimal)Math.Pow(10, casas));
    }

    private static JsonNode DefinicaoDoDecimal(JsonNode campo)
    {
        campo["$ref"]!.GetValue<string>().Should().Be("comuns.schema.json#/$defs/decimalDeEtapaEPrazo");
        return LeituraDoEsquemaDeTeste.LerCampo("comuns.schema.json", "/$defs/decimalDeEtapaEPrazo");
    }

}
