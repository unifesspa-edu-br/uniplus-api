namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DocumentoDaConfiguracao;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

/// <summary>
/// A divulgação e a taxa de inscrição são copiadas com os códigos como foram escritos; a regra do nome abreviado e os rótulos dos
/// fundamentos não entram, e o bloco ausente é nulo.
/// </summary>
public sealed class DivulgacaoETaxaDoDocumentoLidasTests
{
    private static DeclaracoesDoDocumento Lidas(string json) => DeclaracoesDoDocumentoLidas.De(JsonNode.Parse(json)!.AsObject());

    [Fact(DisplayName = "A divulgação guarda os campos públicos e a justificativa, sem a regra do nome abreviado")]
    public void Divulgacao_GuardaOsCamposPublicos()
    {
        DivulgacaoNoDocumento? divulgacao = Lidas("""
            { "divulgacao": { "camposPublicos": [ "NUMERO_INSCRICAO", "NOME" ], "justificativa": "Publicidade do resultado", "regraNomeAbreviado": "só leitura" } }
            """).Divulgacao;

        divulgacao.Should().NotBeNull();
        divulgacao!.CamposPublicos.Should().Equal("NUMERO_INSCRICAO", "NOME");
        divulgacao.Justificativa.Should().Be("Publicidade do resultado");
    }

    [Fact(DisplayName = "A taxa guarda se cobra, o valor e os fundamentos, sem os rótulos")]
    public void Taxa_GuardaCobrancaValorEFundamentos()
    {
        TaxaNoDocumento? taxa = Lidas("""
            { "taxaDeInscricao": { "cobra": true, "valor": 50.25, "fundamentos": [ "CADASTRO_UNICO", "DOACAO_MEDULA_OSSEA" ], "fundamentosRotulos": [ "só leitura" ] } }
            """).Taxa;

        taxa.Should().NotBeNull();
        (taxa!.Cobra, taxa.Valor).Should().Be((true, "50.25"));
        taxa.Fundamentos.Should().Equal("CADASTRO_UNICO", "DOACAO_MEDULA_OSSEA");
    }

    [Fact(DisplayName = "O valor da taxa fora do alcance do decimal chega como o texto escrito, e não some")]
    public void Taxa_ValorEnorme_ChegaComoTexto() =>
        Lidas("""{ "taxaDeInscricao": { "valor": 1e100 } }""").Taxa!.Valor.Should().Be("1e100");

    [Theory(DisplayName = "Os blocos ausentes ou malformados são nulos, e os blocos vazios dão valores ausentes e listas vazias")]
    [InlineData("{}")]
    [InlineData("""{ "divulgacao": null, "taxaDeInscricao": null }""")]
    [InlineData("""{ "divulgacao": [], "taxaDeInscricao": "x" }""")]
    public void BlocosAusentes_SaoNulos(string json)
    {
        DeclaracoesDoDocumento lidas = Lidas(json);

        lidas.Divulgacao.Should().BeNull();
        lidas.Taxa.Should().BeNull();
    }

    [Fact(DisplayName = "Os blocos vazios dão valores ausentes e listas vazias")]
    public void BlocosVazios_DaoValoresAusentes()
    {
        DeclaracoesDoDocumento lidas = Lidas("""{ "divulgacao": {}, "taxaDeInscricao": { "cobra": null, "valor": null } }""");

        lidas.Divulgacao.Should().BeEquivalentTo(new DivulgacaoNoDocumento([], null));
        lidas.Taxa.Should().BeEquivalentTo(new TaxaNoDocumento(null, null, []));
    }
}
