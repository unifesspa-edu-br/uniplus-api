namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Contratos;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Infrastructure.DocumentoDaConfiguracao;

public sealed class CondicoesDosItensDaBancaNoEsquemaTests
{
    [Theory]
    [InlineData("IGUAL", true)]
    [InlineData("DESCONHECIDO", false)]
    public void Documento_CondicaoDoItem_ConfereOperador(string operador, bool valido)
    {
        JsonObject documento = JsonNode.Parse("""
            {"formato":"uniplus.selecao.configuracao","versaoFormato":1,
             "cronograma":{"fases":[{"chave":"fase","tipoFaseCodigo":"RECURSO",
              "bancasRequeridas":[{"chave":"banca","tipoBancaCodigo":"ANALISE_RECURSOS",
               "itensDeConferencia":[{"chave":"item","texto":"Verificar.",
                "condicoes":[[{"codigoDoDado":"DADO","operador":"IGUAL","valor":true}]]}]}]}]}}
            """)!.AsObject();
        documento["cronograma"]!["fases"]![0]!["bancasRequeridas"]![0]!["itensDeConferencia"]![0]!["condicoes"]![0]![0]!["operador"] = operador;
        new EsquemaDoDocumentoDaConfiguracao().Avaliar(documento).Should().HaveCount(valido ? 0 : 1);
    }
}
