namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Canonicalization;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.Extensions.Logging.Abstractions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services.ExportacaoDaVersaoPublicada;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.DocumentoDaConfiguracao;

public sealed class EnvelopesPublicadosEmProducaoTests
{
    [Theory]
    [InlineData("psr-publicado-em-producao.envelope.json", "bae1a87df1d486d9fe3a5235ce1975e76fcfd908bb6fd18a9d2628b5b2da12d3")]
    [InlineData("medicina-publicado-em-producao.envelope.json", "f2e9014e3517d6a37f7ff05f7032b0cd62541b576c8839c09fbc485f73dca4ae")]
    public void Ler_EnvelopePublicadoEmProducao_ConfereHashRegistradoEFormaCanonica(string arquivo, string hash)
    {
        byte[] bytes = LerBytes(arquivo);
        PerfilCanonicoV1.Instancia.HashHex(bytes).Should().Be(hash);
        JsonObject objeto = JsonNode.Parse(bytes)!.AsObject();
        PerfilCanonicoV1.Instancia.Serializar(objeto).AsSpan().SequenceEqual(bytes).Should().BeTrue();
    }

    [Theory]
    [InlineData("psr-publicado-em-producao.envelope.json")]
    [InlineData("medicina-publicado-em-producao.envelope.json")]
    public void Reidratar_EnvelopeHistoricoRotuladoNaVersaoAtual_EhMalformado(string arquivo)
    {
        Result<EnvelopeReidratado> lido = new EnvelopeCodec().Reidratar(CriarVersao(LerBytes(arquivo), "0.0.60"));

        lido.IsSuccess.Should().BeFalse();
        lido.Error!.Message.Should().Contain("está ausente");
    }

    [Theory]
    [InlineData("psr-publicado-em-producao")]
    [InlineData("medicina-publicado-em-producao")]
    public void Exportar_EnvelopeConvertidoParaAVersaoAtual_ReproduzAExportacaoOriginalDaProducao(string assunto)
    {
        byte[] convertido = EnvelopeDaVersaoAtualComDeclaracoesOpcionaisNulas.De(LerBytes(assunto + ".envelope.json"));
        JsonNode original = JsonNode.Parse(LerBytes(assunto + ".exportacao.json"))!;
        VersaoConfiguracao versao = CriarVersao(
            convertido, "0.0.60", original["id"]!.GetValue<Guid>(), original["publicadoEm"]!.GetValue<DateTimeOffset>());

        List<string> diferencas = [];
        Comparar("$", original, Exportar(versao), diferencas);
        diferencas.Should().BeEmpty();
    }

    [Theory]
    [InlineData("psr-publicado-em-producao")]
    [InlineData("medicina-publicado-em-producao")]
    public void Exportar_Envelope0059_PreservaConteudoEHash(string assunto)
    {
        byte[] bytes = LerBytes(assunto + ".envelope.json");
        JsonNode original = JsonNode.Parse(LerBytes(assunto + ".exportacao.json"))!;
        VersaoConfiguracao versao = CriarVersao(bytes, "0.0.59", original["id"]!.GetValue<Guid>(), original["publicadoEm"]!.GetValue<DateTimeOffset>());
        Result<EnvelopeReidratado> lido = new EnvelopeCodec().Reidratar(versao);
        lido.IsSuccess.Should().BeTrue();
        lido.Value!.Configuracao.Cronograma.CronogramaFases.Should().OnlyContain(f => f.EtapaDePreAnaliseChave == null);
        List<string> diferencas = [];
        Comparar("$", original, Exportar(versao), diferencas);
        diferencas.Should().BeEmpty();
        PerfilCanonicoV1.Instancia.HashHex(bytes).Should().Be(versao.HashConfiguracao);
    }

    [Fact]
    public void Exportar_Envelope0060_ComChaveNaFase_PreservaChaveNoDocumento()
    {
        byte[] convertido = EnvelopeDaVersaoAtualComDeclaracoesOpcionaisNulas.De(LerBytes("psr-publicado-em-producao.envelope.json"));
        JsonObject envelope = JsonNode.Parse(convertido)!.AsObject();
        envelope["cronogramaFases"]!["fases"]![0]!["etapaDePreAnaliseChave"] = "conferir";
        VersaoConfiguracao versao = CriarVersao(PerfilCanonicoV1.Instancia.Serializar(envelope), "0.0.60");
        JsonObject documento = Exportar(versao);
        documento["cronograma"]!["fases"]![0]!["etapaDePreAnaliseChave"]!.GetValue<string>().Should().Be("conferir");
        new Unifesspa.UniPlus.Selecao.Infrastructure.DocumentoDaConfiguracao.EsquemaDoDocumentoDaConfiguracao().Avaliar(documento).Should().BeEmpty();
    }

    private static JsonObject Exportar(VersaoConfiguracao versao)
    {
        Result<EnvelopeReidratado> lido = new EnvelopeCodec().Reidratar(versao);
        lido.IsSuccess.Should().BeTrue($"recusa {lido.Error?.Code}");
        Result<VersaoPublicada> publicada = LeituraDaVersaoPublicada.DaVersaoLida(versao, lido, NullLogger.Instance);
        publicada.IsSuccess.Should().BeTrue();
        Result<JsonObject> exportada = ApoioDaProjecaoDaVersaoPublicada.CriarProjecao().Projetar(publicada.Value!);
        exportada.IsSuccess.Should().BeTrue($"recusa {exportada.Error?.Code}");
        return exportada.Value!;
    }

    private static void Comparar(string caminho, JsonNode? original, JsonNode? atual, List<string> diferencas)
    {
        if (original is JsonObject o && atual is JsonObject a)
        {
            CompararObjeto(caminho, o, a, diferencas);
        }
        else if (original is JsonArray lo && atual is JsonArray la && lo.Count == la.Count)
        {
            CompararLista(caminho, lo, la, diferencas);
        }
        else if (!JsonNode.DeepEquals(original, atual))
        {
            diferencas.Add($"{caminho}: original={original?.ToJsonString() ?? "ausente"} atual={atual?.ToJsonString() ?? "ausente"}");
        }
    }

    private static void CompararObjeto(string caminho, JsonObject original, JsonObject atual, List<string> diferencas)
    {
        foreach (string chave in original.Select(p => p.Key).Union(atual.Select(p => p.Key)).Distinct(StringComparer.Ordinal))
        {
            Comparar($"{caminho}.{chave}", original[chave], atual[chave], diferencas);
        }
    }

    private static void CompararLista(string caminho, JsonArray original, JsonArray atual, List<string> diferencas)
    {
        for (int i = 0; i < original.Count; i++)
        {
            Comparar($"{caminho}[{i}]", original[i], atual[i], diferencas);
        }
    }

    private static byte[] LerBytes(string arquivo) => File.ReadAllBytes(
        Path.Combine(AppContext.BaseDirectory, "Canonicalization", "Fixtures", "historicos-prd", arquivo));

    private static VersaoConfiguracao CriarVersao(byte[] bytes, string versao) =>
        CriarVersao(bytes, versao, Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa"), DateTimeOffset.UnixEpoch);

    private static VersaoConfiguracao CriarVersao(byte[] bytes, string versao, Guid processoId, DateTimeOffset instante)
    {
        string hashDoAto = JsonNode.Parse(bytes)!["hashesEdital"]!["hashSha256"]!.GetValue<string>();
        DocumentoCongelado documento = new(bytes, versao, PerfilCanonicoV1.Instancia.Algoritmo, hashDoAto);
        return VersaoConfiguracao.Abrir(
            processoId, documento, Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb"), "usuario-ficticio", instante);
    }
}
