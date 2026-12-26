namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Canonicalization;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Conferencias;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Canonicalization.ApoioDasBancasCitadasNoEnvelope;

/// <summary>A versão publicada só traz a unidade que cuida das bancas quando a etapa a declara; as formas anteriores não a conhecem.</summary>
public sealed class UnidadeDasBancasNoRegistroPublicadoTests
{
    private const string Chave = "unidadeDasBancas";

    [Fact]
    public void Canonicalizar_EtapaSemUnidade_OmiteAChave()
    {
        JsonObject documento = JsonNode.Parse(new SnapshotPublicacaoCanonicalizer().Canonicalizar(ExemploDeConfiguracao.Entrada()).Bytes)!.AsObject();

        documento["etapas"]!.AsArray().Should().NotBeEmpty().And.OnlyContain(etapa => !etapa!.AsObject().ContainsKey(Chave));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Reidratar_VersaoAtual_RestauraADeclaracao(bool declarada)
    {
        EntradaCanonicalizacao entrada = EntradaCompleta();
        if (declarada) entrada.Processo.Etapas.Single().DefinirUnidadeDasBancas(UnidadesDeTeste.Cga);

        Result<EnvelopeReidratado> lido = Reidratar(entrada, new SnapshotPublicacaoCanonicalizer().Canonicalizar(entrada));

        lido.IsSuccess.Should().BeTrue(lido.Error?.Message);
        lido.Value!.Configuracao.Avaliacao.Etapas.Single().UnidadeDasBancas.Should().Be(declarada ? UnidadesDeTeste.Cga : null);
    }

    [Theory]
    [InlineData("0.0.60")]
    [InlineData("0.0.61")]
    [InlineData("0.0.62")]
    [InlineData("0.0.63")]
    [InlineData("0.0.64")]
    [InlineData("0.0.65")]
    [InlineData("0.0.66")]
    public void LerEtapas_ChaveEmFormaAnterior_Recusa(string versao)
    {
        JsonObject documento = Etapas([]);
        JsonObject etapa = documento["etapas"]![0]!.AsObject();
        if (versao is "0.0.60" or "0.0.61") etapa.Remove("condicaoDoPublico");
        etapa[Chave] = Unidade();
        LeitorEnvelope leitor = new(versao);

        LeituraDasEtapas.LerEtapas(leitor, documento);

        leitor.Erro.Message.Should().Contain(Chave).And.Contain("não pertence");
    }

    [Fact]
    public void LerEtapas_ItemQueNaoEObjeto_Recusa()
    {
        JsonObject documento = Etapas([]);
        documento["etapas"]![0] = "etapa";
        LeitorEnvelope leitor = new("0.0.67");

        LeituraDasEtapas.LerEtapas(leitor, documento);

        leitor.Falhou.Should().BeTrue();
        leitor.Erro.Message.Should().Contain("etapas[0]");
    }

    [Fact]
    public void LerEtapas_ChaveNula_Recusa()
    {
        JsonObject documento = Etapas([]);
        documento["etapas"]![0]![Chave] = null;
        LeitorEnvelope leitor = new("0.0.67");

        LeituraDasEtapas.LerEtapas(leitor, documento);

        leitor.Falhou.Should().BeTrue();
        leitor.Erro.Message.Should().Contain(Chave);
    }

    [Theory]
    [InlineData("origemId")]
    [InlineData("codigo")]
    [InlineData("sigla")]
    [InlineData("nome")]
    public void LerEtapas_UnidadeIncompleta_Recusa(string ausente)
    {
        JsonObject documento = Etapas([]);
        JsonObject unidade = Unidade();
        unidade.Remove(ausente);
        documento["etapas"]![0]![Chave] = unidade;
        LeitorEnvelope leitor = new("0.0.67");

        LeituraDasEtapas.LerEtapas(leitor, documento);

        leitor.Erro.Message.Should().Contain($"etapas[0].{Chave}").And.Contain($"'{ausente}'");
    }

    [Theory]
    [InlineData("0.0.66")]
    [InlineData("0.0.67")]
    public void Reidratar_DocumentoSemAsDeclaracoesNovas_LeVersaoAnterior(string versao)
    {
        EntradaCanonicalizacao entrada = EntradaCompleta();
        SnapshotCanonico atual = new SnapshotPublicacaoCanonicalizer().Canonicalizar(entrada);

        JsonObject documento = JsonNode.Parse(atual.Bytes)!.AsObject();
        RetirarDeclaracoesDaVersao0068(documento);
        Result<EnvelopeReidratado> lido = Reidratar(entrada, atual with { Bytes = Bytes(documento), SchemaVersion = versao });

        lido.IsSuccess.Should().BeTrue(lido.Error?.Message);
        lido.Value!.Configuracao.Avaliacao.Etapas.Single().UnidadeDasBancas.Should().BeNull();
        lido.Value.Configuracao.TipoDeAtoDeReferenciaDaAnalise.Should().BeNull();
    }

    private static JsonObject Unidade() => new() { ["origemId"] = Guid.NewGuid(), ["codigo"] = "CGA", ["sigla"] = "CGA", ["nome"] = "Centro" };

    private static EntradaCanonicalizacao EntradaCompleta()
    {
        EntradaCanonicalizacao entrada = ExemploDeConfiguracao.Entrada();
        TipoDeAtoCongelado ato = new("RESULTADO_CLASSIFICACAO", "Resultado da classificação", true, true, false);
        entrada.Processo.DefinirTaxaInscricao(ConfiguracaoTaxaInscricao.Criar(false, null, null).Value!).IsSuccess.Should().BeTrue();
        return entrada with { DadosDeCatalogo = new(TiposDeAtoCongelados: new Dictionary<string, TipoDeAtoCongelado> { [ato.Codigo] = ato }) };
    }

    private static Result<EnvelopeReidratado> Reidratar(EntradaCanonicalizacao entrada, SnapshotCanonico documento)
    {
        DocumentoCongelado congelado = new(documento.Bytes, documento.SchemaVersion, documento.AlgoritmoHash, entrada.HashDocumento);
        return new EnvelopeCodec().Reidratar(VersaoConfiguracao.Abrir(entrada.Processo.Id, congelado, Guid.NewGuid(), "usuario-ficticio", DateTimeOffset.UnixEpoch));
    }
}
