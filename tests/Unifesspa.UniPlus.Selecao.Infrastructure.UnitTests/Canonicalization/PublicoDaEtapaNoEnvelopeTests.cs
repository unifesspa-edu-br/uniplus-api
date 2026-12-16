namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Canonicalization;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;

using static Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Canonicalization.ApoioDasBancasCitadasNoEnvelope;

public sealed class PublicoDaEtapaNoEnvelopeTests
{
    [Theory]
    [InlineData("0.0.59")]
    [InlineData("0.0.60")]
    [InlineData("0.0.61")]
    public void LerEtapas_CondicaoEmVersaoAntiga_RecusaChave(string versao)
    {
        JsonObject documento = Etapas([]);
        JsonObject etapa = documento["etapas"]![0]!.AsObject();
        if (versao == "0.0.59") EnvelopeDaVersao0060ComDeclaracoesNulas.RetirarAsChavesNovasDaEtapa(etapa);
        etapa["condicaoDoPublico"] = null;
        LeitorEnvelope leitor = new(versao);

        LeituraDasEtapas.LerEtapas(leitor, documento);

        leitor.Erro.Message.Should().Contain("condicaoDoPublico").And.Contain("não pertence");
    }

    [Theory]
    [InlineData("ausente")]
    [InlineData("vazia")]
    [InlineData("tipo")]
    public void LerEtapas_CondicaoMalformada_Recusa(string forma)
    {
        JsonObject documento = Etapas([]);
        JsonObject etapa = documento["etapas"]![0]!.AsObject();
        if (forma == "ausente") etapa.Remove("condicaoDoPublico");
        else etapa["condicaoDoPublico"] = forma == "vazia" ? new JsonArray() : JsonValue.Create("invalida");
        LeitorEnvelope leitor = new();

        LeituraDasEtapas.LerEtapas(leitor, documento);

        leitor.Falhou.Should().BeTrue();
        leitor.Erro.Message.Should().Contain("condicaoDoPublico");
    }

    [Fact]
    public void LerEtapas_CondicaoNula_AceitaAusencia()
    {
        JsonObject documento = Etapas([]);
        documento["etapas"]![0]!["condicaoDoPublico"] = null;
        LeitorEnvelope leitor = new();

        IReadOnlyList<EtapaProcesso> etapas = LeituraDasEtapas.LerEtapas(leitor, documento);

        leitor.Falhou.Should().BeFalse();
        etapas.Single().CondicaoDoPublico.Should().BeNull();
    }

    [Fact]
    public void LerFiltro_ListaVaziaNaVersaoNova_Recusa()
    {
        JsonObject banca = new() { ["filtroDeModalidadesDeclarado"] = true, ["modalidadesDaConvocacao"] = new JsonArray() };
        LeitorEnvelope leitor = new();

        FiltroDeModalidadesNoEnvelope.Ler(leitor, banca, "banca");

        leitor.Falhou.Should().BeTrue();
    }

    [Fact]
    public void VersoesAceitas_IncluiSessentaEUmESessentaEDois()
    {
        EnvelopeCodec codec = new();
        codec.LeAVersao("0.0.62").Should().BeTrue();
        codec.LeAVersao("0.0.61").Should().BeTrue();
    }
}
