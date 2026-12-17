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
    [InlineData("0.0.62", "ausente")]
    [InlineData("0.0.62", "vazia")]
    [InlineData("0.0.62", "tipo")]
    [InlineData("0.0.63", "ausente")]
    [InlineData("0.0.63", "vazia")]
    [InlineData("0.0.63", "tipo")]
    public void LerEtapas_CondicaoMalformada_Recusa(string versao, string forma)
    {
        JsonObject documento = Etapas([]);
        JsonObject etapa = documento["etapas"]![0]!.AsObject();
        if (forma == "ausente") etapa.Remove("condicaoDoPublico");
        else etapa["condicaoDoPublico"] = forma == "vazia" ? new JsonArray() : JsonValue.Create("invalida");
        LeitorEnvelope leitor = new(versao);

        LeituraDasEtapas.LerEtapas(leitor, documento);

        leitor.Falhou.Should().BeTrue();
        leitor.Erro.Message.Should().Contain("condicaoDoPublico");
    }

    [Theory]
    [InlineData("0.0.62")]
    [InlineData("0.0.63")]
    public void LerEtapas_CondicaoNula_AceitaAusencia(string versao)
    {
        JsonObject documento = Etapas([]);
        documento["etapas"]![0]!["condicaoDoPublico"] = null;
        LeitorEnvelope leitor = new(versao);

        IReadOnlyList<EtapaProcesso> etapas = LeituraDasEtapas.LerEtapas(leitor, documento);

        leitor.Falhou.Should().BeFalse();
        etapas.Single().CondicaoDoPublico.Should().BeNull();
    }

    [Theory]
    [InlineData("0.0.62")]
    [InlineData("0.0.63")]
    public void LerFiltro_ListaVaziaNaVersaoNova_Recusa(string versao)
    {
        JsonObject banca = new() { ["filtroDeModalidadesDeclarado"] = true, ["modalidadesDaConvocacao"] = new JsonArray() };
        LeitorEnvelope leitor = new(versao);

        FiltroDeModalidadesNoEnvelope.Ler(leitor, banca, "banca");

        leitor.Falhou.Should().BeTrue();
    }

    [Theory]
    [InlineData("0.0.59")]
    [InlineData("0.0.60")]
    [InlineData("0.0.61")]
    public void LerFiltro_ListaVaziaNaVersaoAntiga_PreservaDeclaracao(string versao)
    {
        JsonObject banca = new() { ["filtroDeModalidadesDeclarado"] = true, ["modalidadesDaConvocacao"] = new JsonArray() };
        LeitorEnvelope leitor = new(versao);

        FiltroDeModalidadesLido filtro = FiltroDeModalidadesNoEnvelope.Ler(leitor, banca, "banca");

        leitor.Falhou.Should().BeFalse();
        filtro.Declaradas.Should().NotBeNull().And.BeEmpty();
    }

    [Theory]
    [InlineData("0.0.62")]
    [InlineData("0.0.63")]
    public void LerFiltro_ListaNulaNaoDeclarada_AceitaAusencia(string versao)
    {
        JsonObject banca = new() { ["filtroDeModalidadesDeclarado"] = false, ["modalidadesDaConvocacao"] = null };
        LeitorEnvelope leitor = new(versao);

        FiltroDeModalidadesLido filtro = FiltroDeModalidadesNoEnvelope.Ler(leitor, banca, "banca");

        leitor.Falhou.Should().BeFalse();
        filtro.Declaradas.Should().BeNull();
    }

    [Fact]
    public void VersoesAceitas_IncluiSessentaEUmESessentaEDois()
    {
        EnvelopeCodec codec = new();
        codec.LeAVersao("0.0.62").Should().BeTrue();
        codec.LeAVersao("0.0.61").Should().BeTrue();
    }
}
