namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Canonicalization;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class PedidoDeReenvioNoCronogramaTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void SerializarELerFase_PedidoDeReenvio_PreservaOValor(bool permite)
    {
        JsonObject fase = JsonNode.Parse(PerfilCanonicoV1.Instancia.Serializar(ApoioDasIdentidadesDasBancasNoEnvelope.SerializarFase(CriarFase(permite))))!.AsObject();
        JsonObject documento = Documento(fase);
        LeitorEnvelope leitor = new();

        IReadOnlyList<FaseCronograma> lidas = LeituraDoCronograma.LerCronogramaFases(leitor, documento);

        fase["permitePedidoDeReenvio"]!.GetValue<bool>().Should().Be(permite);
        leitor.Falhou.Should().BeFalse();
        lidas.Should().ContainSingle().Which.PermitePedidoDeReenvio.Should().Be(permite);
    }

    private static FaseCronograma CriarFase(bool permite) => FaseCronograma.Reidratar(
        ChaveLocal.Criar("fase").Value!, new Guid("6666aaaa-0000-4000-8000-000000000003"),
        OrigensDoTipoDeFaseDeTeste.Da(new Guid("4444dddd-0000-4000-8000-000000000003"), "HABILITACAO", OrigemDataFase.NoEdital,
            agrupaEtapas: false, permitePedidoDeReenvio: permite, coletaInscricao: false, coletaSolicitacaoIsencao: false),
        new DecisoesDeCronogramaDaFase(2, null, null, new UnidadeResponsavelSnapshot(new Guid("5555eeee-0000-4000-8000-000000000003"), "CEPS", "CEPS", "Centro de Processos Seletivos")),
        new PublicacoesDaFase(Produtos: [], RegraRecurso: null), bancasRequeridas: []);

    private static JsonObject Documento(JsonObject fase) => new()
    {
        ["cronogramaFases"] = new JsonObject
        {
            ["origemCandidatos"] = OrigemCandidatos.InscricaoPropria.Codigo(),
            ["fases"] = new JsonArray(fase),
        },
    };
}
