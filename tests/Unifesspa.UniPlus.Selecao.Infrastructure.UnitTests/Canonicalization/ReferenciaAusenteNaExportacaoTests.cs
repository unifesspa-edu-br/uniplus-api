namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Canonicalization;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.Extensions.Logging.Abstractions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services.ExportacaoDaVersaoPublicada;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;
using Unifesspa.UniPlus.Selecao.Infrastructure.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Conferencias;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class ReferenciaAusenteNaExportacaoTests
{
    [Fact]
    public void Exportar_MotivoDeEtapaAusente_LeRegistroERecusaMontagem() =>
        ConferirRecusa(conteudo => conteudo["motivosDeDecisao"] = SerializacaoDosMotivosDeDecisao.Serializar([Motivo()]));

    [Fact]
    public void Exportar_EtapaComFaseInexistente_LeRegistroSucessorERecusaMontagem() =>
        ConferirRecusa(conteudo => conteudo["etapas"]![0]!["faseCodigo"] = "FASE_INEXISTENTE");

    private static void ConferirRecusa(Action<JsonObject> alterar)
    {
        VersaoConfiguracao versao = VersaoSucessora(alterar);
        Result<EnvelopeReidratado> lido = new EnvelopeCodec().Reidratar(versao);
        lido.IsSuccess.Should().BeTrue(lido.Error?.Message);
        Result<VersaoPublicada> publicada = LeituraDaVersaoPublicada.DaVersaoLida(versao, lido, NullLogger.Instance);
        publicada.IsSuccess.Should().BeTrue();
        Result<JsonObject> resultado = ApoioDaProjecaoDaVersaoPublicada.CriarProjecao().Projetar(publicada.Value!);
        resultado.Error!.Code.Should().Be(ErrosCodecEnvelope.EnvelopeMalformado);
        resultado.Error.Message.Should().Be(ApoioDaProjecaoDaVersaoPublicada.MensagemDaRecusa);
    }

    private static VersaoConfiguracao VersaoSucessora(Action<JsonObject> alterar)
    {
        EntradaCanonicalizacao entrada = Entrada();
        JsonObject conteudo = JsonNode.Parse(new SnapshotPublicacaoCanonicalizer().Canonicalizar(entrada).Bytes)!.AsObject();
        VersaoConfiguracao anterior = Versao(conteudo, entrada);
        alterar(conteudo);
        conteudo["retificacao"] = SerializacaoDaRetificacao.Serializar(new RetificacaoDoEdital(anterior.AtoCriadorId, "Correção", []));
        DocumentoCongelado documento = new(PerfilCanonicoV1.Instancia.Serializar(conteudo), anterior.SchemaVersion, anterior.AlgoritmoHash, anterior.AtoCriadorHash);
        return VersaoConfiguracao.Suceder(anterior, documento, Guid.NewGuid(), "usuario-ficticio", DateTimeOffset.UnixEpoch);
    }

    private static MotivoDeDecisaoDeclarado Motivo() => new()
    {
        Tipo = TipoMotivoDeDecisao.Classificacao,
        Codigo = "MOTIVO",
        Lugar = LugarDaDecisao.DaEtapa(Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa")),
        Descricao = "Motivo",
        Sentido = SentidoDoMotivo.Favoravel,
        VersaoDeEntrada = 1,
    };

    private static EntradaCanonicalizacao Entrada()
    {
        EntradaCanonicalizacao entrada = ExemploDeConfiguracao.Entrada();
        TipoDeAtoCongelado ato = new("RESULTADO_CLASSIFICACAO", "Resultado da classificação", true, true, false);
        entrada.Processo.DefinirTaxaInscricao(ConfiguracaoTaxaInscricao.Criar(false, null, null).Value!).IsSuccess.Should().BeTrue();
        return entrada with { DadosDeCatalogo = new(TiposDeAtoCongelados: new Dictionary<string, TipoDeAtoCongelado> { [ato.Codigo] = ato }) };
    }

    private static VersaoConfiguracao Versao(JsonObject conteudo, EntradaCanonicalizacao entrada)
    {
        DocumentoCongelado documento = new(PerfilCanonicoV1.Instancia.Serializar(conteudo), SnapshotPublicacaoCanonicalizer.SchemaVersionAtual, PerfilCanonicoV1.Instancia.Algoritmo, entrada.HashDocumento);
        return VersaoConfiguracao.Abrir(entrada.Processo.Id, documento, Guid.NewGuid(), "usuario-ficticio", DateTimeOffset.UnixEpoch);
    }
}
