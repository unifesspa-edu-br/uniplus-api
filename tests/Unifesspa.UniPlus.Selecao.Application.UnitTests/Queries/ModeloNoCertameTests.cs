namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;

using System.Text.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Cenarios;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;

public sealed class ModeloNoCertameTests
{
    [Fact]
    public void Projetar_SemModelo_DevolveNulo()
    {
        JsonObject envelope = new EnvelopeDoCertameBuilder().Construir();
        ProjecaoDoCertameDeTeste.Projetado(envelope).DocumentosExigidos[0].Modelo.Should().BeNull();
    }

    [Fact]
    public void Projetar_ModeloCongelado_DevolveSomenteDadosPublicosEEnderecos()
    {
        JsonObject envelope = new EnvelopeDoCertameBuilder().Construir();
        envelope["documentosExigidos"]!["exigencias"]![0]!["modelo"] = JsonNode.Parse("""
            {"modeloId":"aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa","nome":"Declaração","arquivos":[
              {"formato":"PDF","tamanhoBytes":123,"hashSha256":"aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa","chaveNoAcervo":"modelos/a"},
              {"formato":"DOCX","tamanhoBytes":456,"hashSha256":"bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb","chaveNoAcervo":"modelos/b"}]}
            """);
        CertamePublicadoDto certame = ProjecaoDoCertameDeTeste.Projetado(envelope);
        ModeloDocumentalCertameDto modelo = certame.DocumentosExigidos[0].Modelo!;
        modelo.Nome.Should().Be("Declaração");
        modelo.Arquivos.Select(a => (a.Formato.Codigo, a.TamanhoBytes, a.UrlDownload.ToString())).Should().Equal(
            ("PDF", 123L, "https://acervo.teste/modelos/a"), ("DOCX", 456L, "https://acervo.teste/modelos/b"));
        JsonNode json = JsonSerializer.SerializeToNode(modelo, ProjecaoDoCertamePublicado.OpcoesDoDocumento)!;
        json.AsObject().Select(p => p.Key).Should().Equal("nome", "arquivos");
        json["arquivos"]![0]!.AsObject().Select(p => p.Key).Should().Equal("formato", "tamanhoBytes", "urlDownload");
    }
}
