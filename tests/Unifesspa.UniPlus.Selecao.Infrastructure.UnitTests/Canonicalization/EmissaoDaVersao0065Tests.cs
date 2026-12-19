namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Canonicalization;

using System.Text.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Seed;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Conferencias;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class EmissaoDaVersao0065Tests
{
    [Fact]
    public void Canonicalizar_ComPreenchimento_EmiteELêMesmoBloco()
    {
        EntradaCanonicalizacao entrada = Entrada();
        PreenchimentoDeclarado declarado = new(Regra(TipoRegra.RegraOcupacaoVagas), Regra(TipoRegra.RegraQuadroRemanejamento), null, ["AC"], [new("AC", null)]);
        Result resultado = entrada.Processo.DefinirPreenchimentoDasVagas(declarado);
        resultado.IsSuccess.Should().BeTrue(string.Join(", ", resultado.Errors.Select(erro => erro.Error.Message)));
        JsonObject bloco = SerializacaoDoPreenchimentoDasVagas.Serializar(entrada.Processo.Preenchimento)!.AsObject();
        SnapshotCanonico snapshot = Emitir(entrada);
        snapshot.SchemaVersion.Should().Be("0.0.65");
        JsonNode.DeepEquals(JsonNode.Parse(snapshot.Bytes)!["preenchimentoDasVagas"], bloco).Should().BeTrue();
        Result<EnvelopeReidratado> lido = Ler(snapshot.Bytes, snapshot.SchemaVersion);
        lido.IsSuccess.Should().BeTrue(lido.Error?.Message);
        JsonNode.DeepEquals(SerializacaoDoPreenchimentoDasVagas.Serializar(lido.Value!.Configuracao.Vagas.Preenchimento), bloco).Should().BeTrue();
    }

    [Fact]
    public void Canonicalizar_SemVagas_EmiteChaveNula()
    {
        EntradaCanonicalizacao entrada = Entrada();
        ConfiguracaoClassificacao classificacao = entrada.Processo.Classificacao!;
        entrada = entrada with { Processo = ProcessoSeletivo.Criar("PS Exemplo", TiposDeProcessoDeTeste.Sisu, Unifesspa.UniPlus.Selecao.Domain.Enums.OrigemCandidatos.ImportacaoExterna, Guid.NewGuid(), UnidadeAdministradoraSnapshot.Criar("CEPS", "CEPS", "ceps", "Centro de Processos Seletivos", "ADMINISTRATIVA").Value!, LocalidadeRegente.Criar("1504208", "Marabá", "PA").Value!, IdentificadoresDeTeste.Novo()) };
        entrada.Processo.DefinirOpcoesDeCurso(new(1, false));
        entrada.Processo.DefinirClassificacao(classificacao);
        JsonObject documento = JsonNode.Parse(Emitir(entrada).Bytes)!.AsObject();
        documento.ContainsKey("preenchimentoDasVagas").Should().BeTrue();
        documento["preenchimentoDasVagas"].Should().BeNull();
    }

    [Fact]
    public void Canonicalizar_ComCascataAntiga_OmiteCascataELeEnvelope()
    {
        EntradaCanonicalizacao entrada = Entrada();
        JsonObject cascata = JsonNode.Parse("""{"ordemDeRemanejamento":{"presente":true,"destinoFinalCodigo":"AC","ordens":[{"origem":"PPI","destinos":["AC"]}],"regra":{"codigo":"REMANEJAMENTO_ORDEM_LEI_12711","versao":"v1","hash":"aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa"}}}""")!.AsObject();
        ConfiguracaoCascataRemanejamento antiga = LeituraDaCascata.LerCascataRemanejamento(new LeitorEnvelope(), cascata)!;
        antiga.Should().NotBeNull();
        entrada.Processo.DefinirCascataRemanejamento(antiga).IsSuccess.Should().BeTrue();
        JsonObject documento = JsonNode.Parse(Emitir(entrada).Bytes)!.AsObject();
        documento.ContainsKey("ordemDeRemanejamento").Should().BeFalse();
        Ler(Emitir(entrada).Bytes, "0.0.65").IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void Resumo_MesmoProcessoEmDuasVersoes_DifereEPreservaAntigo()
    {
        SnapshotCanonico atual = Emitir(Entrada());
        JsonObject antigo = JsonNode.Parse(atual.Bytes)!.AsObject();
        antigo.Remove("preenchimentoDasVagas");
        antigo["ordemDeRemanejamento"] = new JsonObject { ["presente"] = false };
        byte[] bytes = PerfilCanonicoV1.Instancia.Serializar(antigo);
        string hash = PerfilCanonicoV1.Instancia.HashHex(bytes);
        Ler(bytes, "0.0.64").IsSuccess.Should().BeTrue();
        PerfilCanonicoV1.Instancia.HashHex(bytes).Should().Be(hash).And.NotBe(PerfilCanonicoV1.Instancia.HashHex(atual.Bytes));
    }

    private static EntradaCanonicalizacao Entrada()
    {
        EntradaCanonicalizacao entrada = ExemploDeConfiguracao.Entrada();
        entrada.Processo.DefinirTaxaInscricao(ConfiguracaoTaxaInscricao.Criar(false, null, null).Value!).IsSuccess.Should().BeTrue();
        TipoDeAtoCongelado ato = new("RESULTADO_CLASSIFICACAO", "Resultado da classificação", true, true, false);
        return entrada with { DadosDeCatalogo = new(TiposDeAtoCongelados: new Dictionary<string, TipoDeAtoCongelado> { [ato.Codigo] = ato }) };
    }

    private static RegraCitada Regra(TipoRegra tipo)
    {
        RegraCatalogoSeedItem item = RegraCatalogoSeed.Itens.Where(regra => regra.Tipo == tipo).ElementAt(4);
        RegraCatalogo regra = RegraCatalogo.Criar(item.Codigo, item.Versao, item.Tipo, JsonSerializer.Deserialize<JsonElement>(item.DeclaracaoDaRegraJson), JsonSerializer.Deserialize<JsonElement>(item.InvariantesJson), item.BaseLegal);
        return new(RegraDoCatalogoCitada.De(regra));
    }

    private static SnapshotCanonico Emitir(EntradaCanonicalizacao entrada) => new SnapshotPublicacaoCanonicalizer().Canonicalizar(entrada);

    private static Result<EnvelopeReidratado> Ler(byte[] bytes, string versao)
    {
        DocumentoCongelado documento = new(bytes, versao, PerfilCanonicoV1.Instancia.Algoritmo, new string('a', 64));
        return new EnvelopeCodec().Reidratar(VersaoConfiguracao.Abrir(Guid.NewGuid(), documento, Guid.NewGuid(), "usuario-ficticio", DateTimeOffset.UnixEpoch));
    }
}
