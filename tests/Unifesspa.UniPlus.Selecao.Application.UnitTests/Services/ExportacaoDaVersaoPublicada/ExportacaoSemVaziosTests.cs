namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.ExportacaoDaVersaoPublicada;

using System.Text;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.Extensions.Logging.Abstractions;

using Unifesspa.UniPlus.Kernel.Results;

using Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Application.Services.ExportacaoDaVersaoPublicada;
using Unifesspa.UniPlus.Selecao.Application.Services.Retificacao;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Infrastructure.DocumentoDaConfiguracao;

public sealed class ExportacaoSemVaziosTests
{
    private static readonly DateTimeOffset Instante = new(2026, 3, 13, 19, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Projetar_EnvelopeDeExemplo_OmiteVaziosEPermiteIdaEVolta()
    {
        byte[] bytes = EnvelopeComReferencias();
        VersaoConfiguracao versao = VersaoConfiguracao.Abrir(Guid.NewGuid(),
            new DocumentoCongelado(bytes, "1.0", "canonical-json/sha256@v1", new string('a', 64)),
            Guid.NewGuid(), "conta-teste", Instante);
        EsquemaDoDocumentoDaConfiguracao esquema = new();
        ProjecaoDaVersaoPublicada projecao = new(esquema, NullLogger<ProjecaoDaVersaoPublicada>.Instance);
        Result<JsonObject> resultado = projecao.Projetar(new(versao.ProcessoSeletivoId, versao.NumeroVersao, Instante, versao.ConfiguracaoCongelada));
        resultado.IsSuccess.Should().BeTrue();
        JsonObject documento = resultado.Value!;
        ConferirSemVazios(documento);
        esquema.Avaliar(documento).Should().BeEmpty();
        new NormalizacaoDoDocumento(esquema.Forma).Normalizar(documento).Should().BeEmpty();
        new ComparacaoComAVersaoBase(projecao, esquema).Comparar(versao, documento).Itens.Should().BeEmpty();
        Encoding.UTF8.GetBytes(versao.ConfiguracaoCongelada).Should().Equal(bytes);
    }

    [Fact]
    public void Projetar_BancasComVazios_OmiteModalidadesItensECondicoes()
    {
        const string congelado = """
            {"etapas":[{"chave":"etapa","bancas":[
              {"chave":"a","filtroDeModalidadesDeclarado":true,"modalidadesDaConvocacao":[],"itensDeConferencia":[]},
              {"chave":"b","itensDeConferencia":[{"chave":"a","texto":"A","condicoes":null},{"chave":"b","texto":"B","condicoes":[]}]}
            ]}]}
            """;
        ProjecaoDaVersaoPublicada projecao = new(new EsquemaDoDocumentoDaConfiguracao(), NullLogger<ProjecaoDaVersaoPublicada>.Instance);
        JsonArray bancas = projecao.Projetar(new(Guid.Empty, 1, Instante, congelado)).Value!["etapas"]![0]!["bancas"]!.AsArray();
        bancas[0]!.AsObject().ContainsKey("modalidadesDaConvocacao").Should().BeFalse();
        bancas[0]!.AsObject().ContainsKey("itensDeConferencia").Should().BeFalse();
        bancas[1]!["itensDeConferencia"]!.AsArray().Should().OnlyContain(item => !item!.AsObject().ContainsKey("condicoes"));
    }

    private static byte[] EnvelopeComReferencias()
    {
        JsonObject envelope = JsonNode.Parse(EnvelopeProjetavelDeTeste.Bytes)!.AsObject();
        envelope["tiposDeAto"] = JsonNode.Parse("""[{"codigo":"INSCRICAO","nome":"Inscrição"}]""");
        envelope["cronogramaFases"]!["fases"]![0]!["chave"] = "inscricao";
        envelope["etapas"]![0]!["chave"] = "prova";
        envelope["documentosExigidos"]!["exigencias"]![0]!["chave"] = "comprovante";
        envelope["ofertas"]![0]!["ofertaCursoCodigo"] = "CURSO";
        envelope["documentosExigidos"]!["exigencias"]![0]!["condicoes"]![0]![0]!["operador"] = "ALGUM_DE";
        return Encoding.UTF8.GetBytes(envelope.ToJsonString());
    }

    private static void ConferirPropriedade(JsonNode? valor)
    {
        if (valor is JsonObject filho) filho.Should().NotBeEmpty();
        ConferirSemVazios(valor);
    }

    private static void ConferirSemVazios(JsonNode? no)
    {
        no.Should().NotBeNull();
        if (no is JsonObject objeto)
        {
            foreach (KeyValuePair<string, JsonNode?> propriedade in objeto)
                ConferirPropriedade(propriedade.Value);
        }
        else if (no is JsonArray lista)
        {
            lista.Should().NotBeEmpty();
            foreach (JsonNode? item in lista)
                ConferirSemVazios(item);
        }
    }
}
