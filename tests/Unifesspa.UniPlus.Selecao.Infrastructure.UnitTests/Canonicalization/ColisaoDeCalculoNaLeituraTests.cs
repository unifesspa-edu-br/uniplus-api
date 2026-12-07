namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Canonicalization;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Conferencias;

public sealed class ColisaoDeCalculoNaLeituraTests
{
    [Fact]
    public void Reidratar_DocumentoComCalculoIgualAoDado_RecusaColisao()
    {
        EntradaCanonicalizacao entrada = ExemploDeConfiguracao.Entrada();
        TipoDeAtoCongelado ato = new("RESULTADO_CLASSIFICACAO", "Resultado da classificação", true, true, false);
        entrada = entrada with { DadosDeCatalogo = new(TiposDeAtoCongelados: new Dictionary<string, TipoDeAtoCongelado> { [ato.Codigo] = ato }) };
        entrada.Processo.DefinirTaxaInscricao(ConfiguracaoTaxaInscricao.Criar(false, null, null).Value!).IsSuccess.Should().BeTrue();
        SnapshotCanonico snapshot = new SnapshotPublicacaoCanonicalizer().Canonicalizar(entrada);
        JsonObject documento = JsonNode.Parse(snapshot.Bytes)!.AsObject();
        PrepararColisao(documento);

        Result<EnvelopeReidratado> lido = Reidratar(documento, snapshot, entrada);

        lido.Error!.Message.Should().Be($"'calculosDosDados': {RegrasDaColeta.MensagemDeColisao}");
    }

    private static Result<EnvelopeReidratado> Reidratar(JsonObject documento, SnapshotCanonico snapshot, EntradaCanonicalizacao entrada)
    {
        byte[] bytes = PerfilCanonicoV1.Instancia.Serializar(documento);
        DocumentoCongelado congelado = new(bytes, snapshot.SchemaVersion, snapshot.AlgoritmoHash, entrada.HashDocumento);
        VersaoConfiguracao versao = VersaoConfiguracao.Abrir(entrada.Processo.Id, congelado, Guid.NewGuid(), "usuario-ficticio", DateTimeOffset.UnixEpoch);
        return new EnvelopeCodec().Reidratar(versao);
    }

    private static void PrepararColisao(JsonObject documento)
    {
        JsonObject formulario = FormularioComTermosNoEnvelope.Formulario("HABILITACAO");
        formulario["paginas"] = new JsonArray(FormularioComTermosNoEnvelope.Pagina("PAGINA", 0, "SECAO", null), FormularioComTermosNoEnvelope.Pagina("REVISAO", 1, "BLOCO", "REVISAO_E_ACEITE"));
        documento["formularios"] = new JsonArray(formulario);
        JsonObject dado = ConferenciaDoVocabularioRecusadaNoEnvelopeTests.Dado("RENDA", 0);
        dado["formularioCodigo"] = "HABILITACAO";
        documento["dadosDosFormularios"] = new JsonArray(dado);
        documento["calculosDosDados"] = Documento()["calculosDosDados"]!.DeepClone();
    }

    private static JsonObject Documento() => new()
    {
        ["calculosDosDados"] = new JsonArray(new JsonObject
        {
            ["codigoDoDado"] = "RENDA",
            ["regras"] = new JsonArray(new JsonObject { ["ordem"] = 0, ["contribui"] = null, ["quando"] = null }),
        }),
    };

}
