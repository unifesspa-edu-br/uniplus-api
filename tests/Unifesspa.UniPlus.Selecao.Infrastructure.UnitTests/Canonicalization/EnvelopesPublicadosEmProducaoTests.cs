namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Canonicalization;

using System.Text.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;
using AwesomeAssertions.Execution;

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
    [InlineData("psr-publicado-em-producao.envelope.json", "bae1a87df1d486d9fe3a5235ce1975e76fcfd908bb6fd18a9d2628b5b2da12d3")]
    [InlineData("medicina-publicado-em-producao.envelope.json", "f2e9014e3517d6a37f7ff05f7032b0cd62541b576c8839c09fbc485f73dca4ae")]
    public void Reidratar_EnvelopeHistorico_LeEExportaNasDuasVersoes(string arquivo, string hashRegistradoEmProducao)
    {
        byte[] bytes = LerBytes(arquivo);
        VersaoConfiguracao historica = CriarVersao(bytes, "0.0.59");
        historica.HashConfiguracao.Should().Be(hashRegistradoEmProducao);
        VersaoConfiguracao atual = CriarVersao(EnvelopeComAsChavesDaDistribuicao.De(bytes), "0.0.60");
        Result<EnvelopeReidratado> lido = Ler(historica);
        Result<EnvelopeReidratado> relido = Ler(historica);
        Result<EnvelopeReidratado> lidoAtual = Ler(atual);
        JsonObject exportado = Exportar(historica, lido);
        JsonObject exportadoAtual = Exportar(atual, lidoAtual);
        JsonNode.DeepEquals(exportado, exportadoAtual).Should().BeTrue();
        ConferirArvore(relido.Value!, lido.Value!);
        ConferirArvore(lidoAtual.Value!, lido.Value!);
    }

    [Theory]
    [InlineData("psr-publicado-em-producao")]
    [InlineData("medicina-publicado-em-producao")]
    public void Exportar_EnvelopeHistorico_ReproduzAExportacaoOriginalDaProducao(string assunto)
    {
        byte[] bytes = LerBytes(assunto + ".envelope.json");
        JsonNode original = JsonNode.Parse(LerBytes(assunto + ".exportacao.json"))!;
        VersaoConfiguracao versao = CriarVersao(
            bytes, "0.0.59", original["id"]!.GetValue<Guid>(), original["publicadoEm"]!.GetValue<DateTimeOffset>());
        JsonObject atual = Exportar(versao, Ler(versao));

        List<string> diferencas = [];
        Comparar("$", original, atual, diferencas);
        diferencas.Should().BeEmpty();
    }

    private static void Comparar(string caminho, JsonNode? original, JsonNode? atual, List<string> diferencas)
    {
        if (original is JsonObject o && atual is JsonObject a)
        {
            foreach (string chave in o.Select(p => p.Key).Union(a.Select(p => p.Key)).Distinct(StringComparer.Ordinal))
            {
                Comparar($"{caminho}.{chave}", o[chave], a[chave], diferencas);
            }
        }
        else if (original is JsonArray lo && atual is JsonArray la && lo.Count == la.Count)
        {
            for (int i = 0; i < lo.Count; i++)
            {
                Comparar($"{caminho}[{i}]", lo[i], la[i], diferencas);
            }
        }
        else if (!JsonNode.DeepEquals(original, atual))
        {
            diferencas.Add($"{caminho}: original={original?.ToJsonString() ?? "ausente"} atual={atual?.ToJsonString() ?? "ausente"}");
        }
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

    private static void ConferirArvore(EnvelopeReidratado obtido, EnvelopeReidratado esperado)
    {
        using AssertionScope escopo = new();
        obtido.Should().BeEquivalentTo(esperado, opcoes => opcoes
            .Excluding(membro => membro.Name.EndsWith("Id", StringComparison.Ordinal))
            .Using<JsonElement>(contexto => JsonElement.DeepEquals(contexto.Subject, contexto.Expectation).Should().BeTrue())
            .WhenTypeIs<JsonElement>());
        int diferencas = escopo.Discard().Length;
        diferencas.Should().Be(0, "a árvore reidratada deve preservar o conteúdo");
    }

    private static byte[] LerBytes(string arquivo) => File.ReadAllBytes(
        Path.Combine(AppContext.BaseDirectory, "Canonicalization", "Fixtures", "historicos-prd", arquivo));

    private static VersaoConfiguracao CriarVersao(byte[] bytes, string versao) =>
        CriarVersao(bytes, versao, Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa"), DateTimeOffset.UnixEpoch);

    private static VersaoConfiguracao CriarVersao(byte[] bytes, string versao, Guid processoId, DateTimeOffset instante)
    {
        string hashDoAto = JsonNode.Parse(bytes)!["hashesEdital"]!["hashSha256"]!.GetValue<string>();
        DocumentoCongelado documento = new(bytes, versao, PerfilCanonicoV1.Instancia.Algoritmo, hashDoAto);
        return VersaoConfiguracao.Abrir(processoId, documento, Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb"), "usuario-ficticio", instante);
    }

    private static Result<EnvelopeReidratado> Ler(VersaoConfiguracao versao)
    {
        Result<EnvelopeReidratado> resultado = new EnvelopeCodec().Reidratar(versao);
        resultado.IsSuccess.Should().BeTrue($"recusas: {string.Join(", ", resultado.Errors.Select(DescreverRecusa))}");
        return resultado;
    }

    private static string DescreverRecusa(FieldError erro)
    {
        const string prefixo = "Envelope malformado em '";
        string mensagem = erro.Error.Message;
        int fim = mensagem.StartsWith(prefixo, StringComparison.Ordinal) ? mensagem.IndexOf('\'', prefixo.Length) : -1;
        string caminho = erro.Field ?? (fim < 0 ? "não informado" : mensagem[prefixo.Length..fim]);
        return $"{erro.Error.Code} em {caminho}";
    }

    private static JsonObject Exportar(VersaoConfiguracao versao, Result<EnvelopeReidratado> lido)
    {
        Result<VersaoPublicada> publicada = LeituraDaVersaoPublicada.DaVersaoLida(versao, lido, NullLogger.Instance);
        publicada.IsSuccess.Should().BeTrue();
        Result<JsonObject> exportada = ApoioDaProjecaoDaVersaoPublicada.CriarProjecao().Projetar(publicada.Value!);
        exportada.IsSuccess.Should().BeTrue($"recusa {exportada.Error?.Code}");
        return exportada.Value!;
    }
}
