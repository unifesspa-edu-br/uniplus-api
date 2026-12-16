namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DocumentoDaConfiguracao;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using Xunit;

public sealed class CondicaoDoPublicoDaEtapaLidaTests
{
    [Fact]
    public void Ler_AlternativasECondicoes_ConservaCodigosEOrdem()
    {
        IReadOnlyList<EtapaNoDocumento> etapas = EtapasDoDocumentoLidas.De(JsonNode.Parse("""
            [{"chave":"etapa","condicaoDoPublico":[[{"codigoDoDado":"MODALIDADE","operador":"IGUAL","valor":"AC"},{"codigoDoDado":"COR_RACA","operador":"IGUAL","valor":"PARDA"}],[{"codigoDoDado":"MODALIDADE","operador":"IGUAL","valor":"LB_PPI"}]]}]
            """));
        IReadOnlyList<IReadOnlyList<CondicaoSobreDadoNoDocumento>> condicoes = etapas.Single().CondicaoDoPublico!;
        condicoes.Select(static alternativa => alternativa.Count).Should().Equal(2, 1);
        condicoes[0].Select(static condicao => condicao.CodigoDoDado).Should().Equal("MODALIDADE", "COR_RACA");
    }

    [Fact]
    public void Ler_AusenteEVazia_DistingueDeclaracoes()
    {
        IReadOnlyList<EtapaNoDocumento> etapas = EtapasDoDocumentoLidas.De(JsonNode.Parse("""[{"chave":"ausente"},{"chave":"vazia","condicaoDoPublico":[]}]"""));
        etapas[0].CondicaoDoPublico.Should().BeNull();
        etapas[1].CondicaoDoPublico.Should().BeEmpty();
    }
}
