namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Canonicalization;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class PreAnaliseDaFaseNoEnvelopeTests
{
    private const string Campo = "etapaDePreAnaliseChave";

    [Theory]
    [InlineData("conferir")]
    [InlineData(null)]
    public void Versao0060_GravaELerChaveOuNull(string? chave)
    {
        JsonObject fase = Serializar(chave);
        LeitorEnvelope leitor = new();
        IReadOnlyList<FaseCronograma> lidas = Ler(leitor, fase);
        fase.ContainsKey(Campo).Should().BeTrue();
        fase[Campo]?.GetValue<string>().Should().Be(chave);
        leitor.Falhou.Should().BeFalse();
        lidas.Single().EtapaDePreAnaliseChave.Should().Be(chave);
    }

    [Fact]
    public void Versao0060_SemCampo_Recusa()
    {
        JsonObject fase = Serializar(null);
        fase.Remove(Campo);
        LeitorEnvelope leitor = new();
        Ler(leitor, fase);
        leitor.Falhou.Should().BeTrue();
        leitor.Erro.Message.Should().Contain(Campo);
    }

    [Fact]
    public void Versao0059_SemCampo_LeNull()
    {
        JsonObject fase = Serializar(null);
        fase.Remove(Campo);
        LeitorEnvelope leitor = new("0.0.59");
        IReadOnlyList<FaseCronograma> lidas = Ler(leitor, fase);
        leitor.Falhou.Should().BeFalse();
        lidas.Single().EtapaDePreAnaliseChave.Should().BeNull();
    }

    private static IReadOnlyList<FaseCronograma> Ler(LeitorEnvelope leitor, JsonObject fase) =>
        LeituraDoCronograma.LerCronogramaFases(leitor, new JsonObject
        {
            ["cronogramaFases"] = new JsonObject { ["origemCandidatos"] = "INSCRICAO_PROPRIA", ["fases"] = new JsonArray(fase) },
        });

    private static JsonObject Serializar(string? chave)
    {
        FaseCronograma fase = FaseCronograma.Reidratar(ChaveLocal.Criar("fase").Value!, Guid.Parse("6666aaaa-0000-4000-8000-000000000003"),
            OrigensDoTipoDeFaseDeTeste.Da(Guid.Parse("4444dddd-0000-4000-8000-000000000003"), "HABILITACAO", OrigemDataFase.NoEdital,
                agrupaEtapas: false, permitePedidoDeReenvio: false, coletaInscricao: false, coletaSolicitacaoIsencao: false),
            new DecisoesDeCronogramaDaFase(1, null, null, null) { EtapaDePreAnaliseChave = chave },
            new PublicacoesDaFase([], null), []);
        return JsonNode.Parse(PerfilCanonicoV1.Instancia.Serializar(ApoioDasIdentidadesDasBancasNoEnvelope.SerializarFase(fase)))!.AsObject();
    }
}
