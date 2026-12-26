namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Canonicalization;

using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services.ExportacaoDaVersaoPublicada;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Conferencias;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class VersoesDoEnvelopeTests
{
    [Theory]
    [InlineData("0.0.59", true)]
    [InlineData("0.0.60", true)]
    [InlineData("0.0.58", false)]
    [InlineData("0.0.61", true)]
    [InlineData("0.0.62", true)]
    [InlineData("0.0.63", true)]
    [InlineData("0.0.64", true)]
    [InlineData("0.0.65", true)]
    [InlineData("0.0.66", true)]
    [InlineData("0.0.67", true)]
    [InlineData("0.0.68", true)]
    [InlineData("0.0.69", false)]
    public void LeAVersao_VersaoInformada_ReconheceSomenteVersoesAceitas(string versao, bool aceita) =>
        new EnvelopeCodec().LeAVersao(versao).Should().Be(aceita);

    [Theory]
    [InlineData("envelope.json", "2d6f3710c59a067f0e9bce2b972e94b68d3f46c68b6ac6ae6064e624370878ed", false)]
    [InlineData("envelope-rico.json", "3f2fe7228c631c08a741f52939722ec35ac8a50e14d52f1c8f35d4cc511839d7", true)]
    [InlineData("envelope-cascata.json", "c36245602b2ecaa905fb5868fa55107ad898f6c59198d2837bdbf98badc0de61", false)]
    public void Reidratar_EnvelopeDeReferencia_PreservaEvidenciaEExportacao(string arquivo, string hash, bool reidratavel)
    {
        string historico = EnvelopesDeReferenciaDeTeste.Ler(Path.Join("historicos", arquivo)).Trim();
        string atual = EnvelopesDeReferenciaDeTeste.Ler(arquivo).Trim();
        byte[] bytes = Encoding.UTF8.GetBytes(historico);
        JsonObject objeto = JsonNode.Parse(bytes)!.AsObject();
        PerfilCanonicoV1.Instancia.HashHex(bytes).Should().Be(hash);
        PerfilCanonicoV1.Instancia.Serializar(objeto).Should().Equal(bytes);
        VersaoConfiguracao versao = CriarVersao(bytes, objeto, "0.0.59");
        ConferirLeitura(versao, reidratavel);
        ConferirExportacoes(arquivo, historico, atual);
        byte[] convertido = EnvelopeDaVersao0060ComDeclaracoesNulas.De(bytes);
        ConferirLeitura(CriarVersao(convertido, objeto, "0.0.60"), reidratavel);
        ConferirLeitura(CriarVersao(convertido, objeto, "0.0.61"), reidratavel);
    }

    private static void ConferirExportacoes(string arquivo, string historico, string atual)
    {
        JsonObject exportacaoHistorica = Exportar(historico);
        JsonObject exportacaoAtual = Exportar(arquivo == "envelope.json" ? AjustarIdentificadores(atual) : atual);
        if (arquivo == "envelope-rico.json")
        {
            ConferirRemanejamento(exportacaoHistorica, exportacaoAtual);
        }
        if (arquivo == "envelope.json")
        {
            ConferirHomologacaoDasInscricoes(exportacaoHistorica, exportacaoAtual);
        }
        ConferirIgualdade(exportacaoHistorica, exportacaoAtual);
    }

    private static void ConferirIgualdade(JsonObject exportacaoHistorica, JsonObject exportacaoAtual) =>
        JsonNode.DeepEquals(exportacaoHistorica, exportacaoAtual).Should().BeTrue(
            "as exportações devem coincidir. Anterior: {0}\nAtual: {1}",
            exportacaoHistorica.ToJsonString(new JsonSerializerOptions { WriteIndented = true }),
            exportacaoAtual.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));

    // O texto já chega com os identificadores trocados por GUID, e a regra de recurso desloca os seguintes.
    private static string AjustarIdentificadores(string documento) => Regex.Replace(documento, @"([0-9a-f]{8})-0000-0000-0000-000000000000", static correspondencia =>
    {
        uint numero = uint.Parse(correspondencia.Groups[1].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        return numero < 4 ? correspondencia.Value : $"{(numero - 1).ToString("x8", CultureInfo.InvariantCulture)}-0000-0000-0000-000000000000";
    });

    private static void ConferirHomologacaoDasInscricoes(JsonObject historica, JsonObject atual)
    {
        JsonObject faseHistorica = FaseDeInscricao(historica);
        JsonObject faseAtual = FaseDeInscricao(atual);
        faseHistorica["regraRecurso"].Should().BeNull();
        faseAtual["regraRecurso"].Should().NotBeNull();
        JsonArray publicacoesHistoricas = faseHistorica["publicacoesPrevistas"]!.AsArray();
        JsonArray publicacoesAtuais = faseAtual["publicacoesPrevistas"]!.AsArray();
        publicacoesHistoricas.Count(p => p!["papel"]!.GetValue<string>() == "PRELIMINAR").Should().Be(0);
        JsonNode preliminar = publicacoesAtuais.Single(p => p!["papel"]!.GetValue<string>() == "PRELIMINAR")!;
        preliminar["atoCodigo"]!.GetValue<string>().Should().Be("INSCRICAO");

        // A regra de recurso e o resultado preliminar da homologação das inscrições entraram no exemplo; o objeto novo desloca os identificadores seguintes.
        faseHistorica.Remove("regraRecurso");
        faseAtual.Remove("regraRecurso");
        publicacoesAtuais.Remove(preliminar);
    }

    private static JsonObject FaseDeInscricao(JsonObject exportacao) => exportacao["cronograma"]!["fases"]!.AsArray()
        .Select(fase => fase!.AsObject()).Single(fase => fase["tipoFaseCodigo"]!.GetValue<string>() == "INSCRICAO");

    private static void ConferirRemanejamento(JsonObject exportacaoHistorica, JsonObject exportacaoAtual)
    {
        exportacaoHistorica["ordemDeRemanejamento"].Should().NotBeNull();
        exportacaoHistorica["ordemDeRemanejamento"]!["destinos"]!.AsArray().Count.Should().Be(56);
        exportacaoAtual["preenchimentoDasVagas"].Should().NotBeNull();
        JsonArray ordem = exportacaoAtual["preenchimentoDasVagas"]!["ordemDeOcupacao"]!.AsArray();
        ordem.Select(item => item!.GetValue<string>()).Should().Equal(
            "AC", "LI_EP", "LI_PCD", "LI_Q", "LI_PPI", "LB_EP", "LB_PCD", "LB_Q", "LB_PPI");
        exportacaoAtual["preenchimentoDasVagas"]!["quadroDeRemanejamento"]!.AsArray().Count.Should().Be(9);

        // O remanejamento mudou de forma na versão 0.0.65.
        exportacaoHistorica.Remove("ordemDeRemanejamento");
        exportacaoHistorica.Remove("preenchimentoDasVagas");
        exportacaoAtual.Remove("ordemDeRemanejamento");
        exportacaoAtual.Remove("preenchimentoDasVagas");
    }

    private static void ConferirLeitura(VersaoConfiguracao versao, bool reidratavel)
    {
        Result<EnvelopeReidratado> lido = new EnvelopeCodec().Reidratar(versao);
        lido.IsSuccess.Should().Be(reidratavel, lido.Error?.Message);
        if (!reidratavel)
        {
            lido.Error!.Message.Should().Contain("dependenciasEntreItens");
        }
    }

    [Fact]
    public void Canonicalizar_Entrada_GravaVersaoAtual() =>
        new SnapshotPublicacaoCanonicalizer().Canonicalizar(ExemploDeConfiguracao.Entrada()).SchemaVersion.Should().Be("0.0.68");

    [Fact]
    public void Emitir_ProcessoSemPreenchimento_EmiteBlocoNulo()
    {
        SnapshotCanonico versaoPublicada = new SnapshotPublicacaoCanonicalizer().Canonicalizar(ExemploDeConfiguracao.Entrada());
        JsonObject payload = JsonNode.Parse(versaoPublicada.Bytes)!.AsObject();
        payload.ContainsKey("preenchimentoDasVagas").Should().BeTrue();
        payload["preenchimentoDasVagas"].Should().BeNull();
        payload.ContainsKey("ordemDeRemanejamento").Should().BeFalse();
    }

    [Theory]
    [InlineData("0.0.60")]
    [InlineData("0.0.61")]
    public void Reidratar_EnvelopeRicoAnteriorRotuladoNasVersoes0060E0061_EhMalformado(string versao)
    {
        byte[] bytes = EnvelopeDaVersao0060ComDeclaracoesNulas.ApenasComOTipoDaEtapaDaVersaoAtual(
            Encoding.UTF8.GetBytes(EnvelopesDeReferenciaDeTeste.Ler(Path.Join("historicos", "envelope-rico.json")).Trim()));

        Result<EnvelopeReidratado> lido = new EnvelopeCodec().Reidratar(CriarVersao(bytes, JsonNode.Parse(bytes)!.AsObject(), versao));

        lido.IsSuccess.Should().BeFalse();
        lido.Error!.Message.Should().Contain("regraDeDivisaoDeVotos").And.Contain("está ausente");
    }

    [Theory]
    [InlineData("0.0.64", "preenchimentoDasVagas")]
    [InlineData("0.0.65", "ordemDeRemanejamento")]
    public void Reidratar_BlocoDaOutraVersao_Recusa(string versao, string intruso)
    {
        SnapshotCanonico versaoPublicada = new SnapshotPublicacaoCanonicalizer().Canonicalizar(ExemploDeConfiguracao.Entrada());
        JsonObject payload = JsonNode.Parse(versaoPublicada.Bytes)!.AsObject();
        payload[intruso] = null;
        if (versao == "0.0.64") payload["ordemDeRemanejamento"] = null;
        byte[] bytes = PerfilCanonicoV1.Instancia.Serializar(payload);
        Result<EnvelopeReidratado> resultado = new EnvelopeCodec().Reidratar(CriarVersao(bytes, payload, versao));
        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Message.Should().Contain(intruso);
    }

    private static VersaoConfiguracao CriarVersao(byte[] bytes, JsonObject objeto, string versao)
    {
        string hashDoAto = objeto["hashesEdital"]!["hashSha256"]!.GetValue<string>();
        DocumentoCongelado documento = new(bytes, versao, PerfilCanonicoV1.Instancia.Algoritmo, hashDoAto);
        return VersaoConfiguracao.Abrir(Guid.NewGuid(), documento, Guid.NewGuid(), "usuario-ficticio", DateTimeOffset.UnixEpoch);
    }

    private static JsonObject Exportar(string documentoPublicado) => ApoioDaProjecaoDaVersaoPublicada.CriarProjecao()
        .Projetar(new VersaoPublicada(Guid.Empty, 1, DateTimeOffset.UnixEpoch, documentoPublicado)).Value!;
}
