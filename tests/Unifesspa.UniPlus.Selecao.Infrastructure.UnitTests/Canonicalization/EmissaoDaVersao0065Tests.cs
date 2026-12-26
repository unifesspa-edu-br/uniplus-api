namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Canonicalization;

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
    public void Emitir_ComPreenchimento_LeMesmoBloco()
    {
        EntradaCanonicalizacao entrada = Entrada();
        PreenchimentoDeclarado declarado = new(Regra(TipoRegra.RegraOcupacaoVagas), Regra(TipoRegra.RegraQuadroRemanejamento), null, ["AC"], [new("AC", null)]);
        Result resultado = entrada.Processo.DefinirPreenchimentoDasVagas(declarado);
        resultado.IsSuccess.Should().BeTrue(string.Join(", ", resultado.Errors.Select(erro => erro.Error.Message)));
        JsonObject bloco = SerializacaoDoPreenchimentoDasVagas.Serializar(entrada.Processo.Preenchimento)!.AsObject();
        SnapshotCanonico versaoPublicada = Emitir(entrada);
        versaoPublicada.SchemaVersion.Should().Be("0.0.68");
        JsonNode.DeepEquals(JsonNode.Parse(versaoPublicada.Bytes)!["preenchimentoDasVagas"], bloco).Should().BeTrue();
        Result<EnvelopeReidratado> lido = Ler(versaoPublicada.Bytes, versaoPublicada.SchemaVersion);
        lido.IsSuccess.Should().BeTrue(lido.Error?.Message);
        JsonNode.DeepEquals(SerializacaoDoPreenchimentoDasVagas.Serializar(lido.Value!.Configuracao.Vagas.Preenchimento), bloco).Should().BeTrue();
    }

    [Fact]
    public void Emitir_SemVagas_EmiteChaveNula()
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
    public void Emitir_ComRemanejamentoAntigo_OmiteOrdemELeDocumento()
    {
        EntradaCanonicalizacao entrada = Entrada();
        JsonObject remanejamentoAntigo = JsonNode.Parse("""{"ordemDeRemanejamento":{"presente":true,"destinoFinalCodigo":"AC","ordens":[{"origem":"PPI","destinos":["AC"]}],"regra":{"codigo":"REMANEJAMENTO_ORDEM_LEI_12711","versao":"v1","hash":"aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa"}}}""")!.AsObject();
        ConfiguracaoCascataRemanejamento antiga = LeituraDaCascata.LerCascataRemanejamento(new LeitorEnvelope(), remanejamentoAntigo)!;
        antiga.Should().NotBeNull();
        entrada.Processo.DefinirCascataRemanejamento(antiga).IsSuccess.Should().BeTrue();
        JsonObject documento = JsonNode.Parse(Emitir(entrada).Bytes)!.AsObject();
        documento.ContainsKey("ordemDeRemanejamento").Should().BeFalse();
        ApoioDasBancasCitadasNoEnvelope.RetirarDeclaracoesDaVersao0068(documento);
        Ler(PerfilCanonicoV1.Instancia.Serializar(documento), "0.0.65").IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void Resumo_DuasVersoesDiferentesEVersaoHistorica_PreservaResumoRegistrado()
    {
        SnapshotCanonico atual = Emitir(Entrada());
        JsonObject antigo = JsonNode.Parse(atual.Bytes)!.AsObject();
        ApoioDasBancasCitadasNoEnvelope.RetirarDeclaracoesDaVersao0068(antigo);
        antigo.Remove("preenchimentoDasVagas");
        antigo["ordemDeRemanejamento"] = new JsonObject { ["presente"] = false };
        byte[] bytes = PerfilCanonicoV1.Instancia.Serializar(antigo);
        Ler(bytes, "0.0.64").IsSuccess.Should().BeTrue();
        PerfilCanonicoV1.Instancia.HashHex(bytes).Should().NotBe(PerfilCanonicoV1.Instancia.HashHex(atual.Bytes));
        string caminho = Path.Join(AppContext.BaseDirectory, "Canonicalization", "Fixtures", "historicos-prd", "medicina-publicado-em-producao.envelope.json");
        byte[] historico = File.ReadAllBytes(caminho);
        PerfilCanonicoV1.Instancia.HashHex(historico).Should().Be("f2e9014e3517d6a37f7ff05f7032b0cd62541b576c8839c09fbc485f73dca4ae");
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
        RegraCatalogo regra = RegrasDoPreenchimentoDeTeste.RegraDaSemente(tipo, 4);
        return new(RegraDoCatalogoCitada.De(regra));
    }

    private static SnapshotCanonico Emitir(EntradaCanonicalizacao entrada) => new SnapshotPublicacaoCanonicalizer().Canonicalizar(entrada);

    private static Result<EnvelopeReidratado> Ler(byte[] bytes, string versao)
    {
        DocumentoCongelado documento = new(bytes, versao, PerfilCanonicoV1.Instancia.Algoritmo, new string('a', 64));
        return new EnvelopeCodec().Reidratar(VersaoConfiguracao.Abrir(Guid.NewGuid(), documento, Guid.NewGuid(), "usuario-ficticio", DateTimeOffset.UnixEpoch));
    }
}
