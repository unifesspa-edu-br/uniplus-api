namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Canonicalization;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;

public sealed class ModeloDaExigenciaNoEnvelopeTests
{
    private static ModeloDaExigencia Modelo() => new(Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa"), "Declarac\u0327a\u0303o",
    [
        new(FormatoDoArquivoDoModelo.Docx, 200, new string('b', 64), "modelos/dois"),
        new(FormatoDoArquivoDoModelo.Pdf, 100, new string('a', 64), "modelos/um"),
    ]);

    [Fact]
    public void Serializar_ModeloComDoisArquivos_NormalizaOrdenaELeDeVolta()
    {
        JsonObject modelo = SerializacaoDoModeloDaExigencia.Serializar(Modelo())!;
        modelo["nome"]!.GetValue<string>().Should().Be("Declaração");
        JsonArray arquivos = modelo["arquivos"]!.AsArray();
        arquivos.Select(a => a!["formato"]!.GetValue<string>()).Should().Equal("PDF", "DOCX");
        arquivos[0]!["contexto"]!["formatoRotulo"]!.GetValue<string>().Should().Be("PDF");
        LeitorEnvelope leitor = new();
        ModeloDaExigencia? lido = LeituraDoModeloDaExigencia.LerModelo(leitor, new JsonObject { ["modelo"] = JsonNode.Parse(modelo.ToJsonString()) }, "exigencia");
        leitor.Falhou.Should().BeFalse();
        lido!.Nome.Should().Be("Declaração");
        lido.Arquivos.Select(a => (a.Formato, a.TamanhoBytes, a.ChaveNoAcervo)).Should().Equal(
            (FormatoDoArquivoDoModelo.Pdf, 100L, "modelos/um"), (FormatoDoArquivoDoModelo.Docx, 200L, "modelos/dois"));
    }

    [Theory]
    [InlineData("nome", "")]
    [InlineData("formato", "EXE")]
    [InlineData("hashSha256", "xyz")]
    [InlineData("chaveNoAcervo", "")]
    public void Ler_CampoInvalido_Recusa(string campo, string valor)
    {
        JsonObject modelo = SerializacaoDoModeloDaExigencia.Serializar(Modelo())!;
        if (campo == "nome") modelo[campo] = valor;
        else modelo["arquivos"]![0]![campo] = valor;
        Recusado(modelo);
    }

    [Theory]
    [InlineData("nome")]
    [InlineData("chaveNoAcervo")]
    public void Ler_TextoAcimaDoLimite_Recusa(string campo)
    {
        JsonObject modelo = SerializacaoDoModeloDaExigencia.Serializar(Modelo())!;
        if (campo == "nome") modelo[campo] = new string('a', 201);
        else modelo["arquivos"]![0]![campo] = new string('a', 501);
        Recusado(modelo);
    }

    [Fact]
    public void Ler_TamanhoNuloOuNegativo_Recusa()
    {
        foreach (int tamanho in new[] { 0, -1 })
        {
            JsonObject modelo = SerializacaoDoModeloDaExigencia.Serializar(Modelo())!;
            modelo["arquivos"]![0]!["tamanhoBytes"] = tamanho;
            Recusado(modelo);
        }
    }

    [Fact]
    public void Ler_ListaVaziaOuComFormatoRepetido_Recusa()
    {
        JsonObject vazio = SerializacaoDoModeloDaExigencia.Serializar(Modelo())!;
        vazio["arquivos"] = new JsonArray();
        Recusado(vazio);
        JsonObject repetido = SerializacaoDoModeloDaExigencia.Serializar(Modelo())!;
        repetido["arquivos"]![1]!["formato"] = "PDF";
        Recusado(repetido);
    }

    [Fact]
    public void Ler_ChaveDesconhecidaOuListaAusente_Recusa()
    {
        JsonObject extra = SerializacaoDoModeloDaExigencia.Serializar(Modelo())!;
        extra["extra"] = true;
        Recusado(extra);
        JsonObject ausente = SerializacaoDoModeloDaExigencia.Serializar(Modelo())!;
        ausente.Remove("arquivos");
        Recusado(ausente);
    }

    [Fact]
    public void Serializar_EReidratarExigencia_PreservaModeloPorIdentificador()
    {
        LeitorEnvelope leitorDaExigencia = new();
        IReadOnlyList<DocumentoExigido> exigencias = ChavesDasExigenciasNoEnvelopeTests.Ler(leitorDaExigencia, ChavesDasExigenciasNoEnvelopeTests.Exigencia());
        Guid id = exigencias[0].Id;
        JsonArray serializadas = SerializacaoDasExigencias.SerializarExigencias(exigencias, new Dictionary<Guid, ModeloDaExigencia> { [id] = Modelo() });
        JsonObject payload = new() { ["documentosExigidos"] = new JsonObject { ["exigencias"] = JsonNode.Parse(serializadas.ToJsonString()) } };
        LeitorEnvelope leitor = new();
        IReadOnlyDictionary<Guid, ModeloDaExigencia> lidos = LeituraDoModeloDaExigencia.Ler(leitor, payload);
        leitor.Falhou.Should().BeFalse();
        lidos[id].Arquivos.Select(a => a.Formato).Should().Equal(FormatoDoArquivoDoModelo.Pdf, FormatoDoArquivoDoModelo.Docx);
        lidos[id].ModeloId.Should().Be(Modelo().ModeloId);
    }

    [Fact]
    public void Serializar_SemModeloOuMapaVazio_MantemOsMesmosBytes()
    {
        LeitorEnvelope leitor = new();
        IReadOnlyList<DocumentoExigido> exigencias = ChavesDasExigenciasNoEnvelopeTests.Ler(leitor, ChavesDasExigenciasNoEnvelopeTests.Exigencia());
        byte[] semMapa = EscritaCanonica.PerfilAtual.Serializar(new JsonObject { ["exigencias"] = SerializacaoDasExigencias.SerializarExigencias(exigencias) });
        byte[] mapaVazio = EscritaCanonica.PerfilAtual.Serializar(new JsonObject { ["exigencias"] = SerializacaoDasExigencias.SerializarExigencias(exigencias, new Dictionary<Guid, ModeloDaExigencia>()) });
        mapaVazio.Should().Equal(semMapa);
    }

    [Fact]
    public void Ler_MaisDeCincoArquivosOuChaveExtraNoArquivo_Recusa()
    {
        JsonObject muitos = SerializacaoDoModeloDaExigencia.Serializar(Modelo())!;
        JsonArray arquivos = muitos["arquivos"]!.AsArray();
        while (arquivos.Count < 6) arquivos.Add(arquivos[0]!.DeepClone());
        Recusado(muitos);
        JsonObject extra = SerializacaoDoModeloDaExigencia.Serializar(Modelo())!;
        extra["arquivos"]![0]!["extra"] = true;
        Recusado(extra);
    }

    private static void Recusado(JsonObject modelo)
    {
        LeitorEnvelope leitor = new();
        LeituraDoModeloDaExigencia.LerModelo(leitor, new JsonObject { ["modelo"] = JsonNode.Parse(modelo.ToJsonString()) }, "exigencia");
        leitor.Falhou.Should().BeTrue();
        leitor.Erro.Message.Should().Contain("exigencia.modelo");
    }
}
