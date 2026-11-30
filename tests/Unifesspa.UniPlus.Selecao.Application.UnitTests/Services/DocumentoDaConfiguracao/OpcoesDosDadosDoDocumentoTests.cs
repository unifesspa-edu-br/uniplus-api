namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DocumentoDaConfiguracao;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

public sealed class OpcoesDosDadosDoDocumentoTests
{
    [Fact]
    public void Ler_OpcoesNaColeta_PreservaOrdemEQuantidades()
    {
        JsonObject documento = JsonNode.Parse("""{"coleta":{"opcoesDosDados":[{"dadoCodigo":"DADO","opcoes":[{"codigo":"B","rotulo":"Segundo"},{"codigo":"A","rotulo":"Primeiro"}],"quantidadeMinimaDeEscolhas":1,"quantidadeMaximaDeEscolhas":2}]}}""")!.AsObject();
        OpcoesDoDadoNoDocumento dado = ColetaDoDocumentoLida.OpcoesDosDados(documento).Single();
        dado.Opcoes.Select(static opcao => opcao.Codigo).Should().Equal("B", "A");
        dado.QuantidadeMinimaDeEscolhas.Should().Be(1);
        dado.QuantidadeMaximaDeEscolhas.Should().Be(2);
    }
}
