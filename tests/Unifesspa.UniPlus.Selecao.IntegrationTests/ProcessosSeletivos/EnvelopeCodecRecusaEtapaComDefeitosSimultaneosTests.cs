namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Xunit;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AdulteracaoDeEnvelopeDeTeste;

/// <summary>
/// Uma etapa do envelope com dois defeitos ao mesmo tempo é recusada pelo primeiro na ordem em que a leitura
/// confere a etapa: forma da etapa, forma dos produtos, forma e regra do período, tipos de decisão, forma das
/// bancas, id de banca repetido, produto duplicado e, por fim, os recursos. A ordem decide qual recusa o cadastro devolve, e a
/// leitura dividida em passos não pode trocá-la.
/// </summary>
public sealed class EnvelopeCodecRecusaEtapaComDefeitosSimultaneosTests
{
    [Fact(DisplayName = "Produto sem chave e período invertido: recusa o produto")]
    public void ProdutoSemChave_PeriodoInvertido_RecusaOProduto()
    {
        Result<EnvelopeReidratado> resultado = ReidratarComEnvelopeAdulterado(envelope =>
        {
            InverterOPeriodo(PrimeiraEtapa(envelope));
            PrimeiraEtapa(envelope)["publicacoesPrevistas"]![0]!.AsObject().Remove("atoCodigo");
        });

        ConferirRecusaEm(resultado, "etapas[0].publicacoesPrevistas[0]");
    }

    [Fact(DisplayName = "Período invertido e tipos de decisão fora de ordem: recusa o período")]
    public void PeriodoInvertido_TiposForaDeOrdem_RecusaOPeriodo()
    {
        Result<EnvelopeReidratado> resultado = ReidratarComEnvelopeAdulterado(envelope =>
        {
            InverterOPeriodo(PrimeiraEtapa(envelope));
            DesordenarOsTiposDeDecisao(PrimeiraEtapa(envelope));
        });

        ConferirRecusaEm(resultado, "etapas[0]", "o período da etapa está invertido");
    }

    [Fact(DisplayName = "Banca com o id repetido e produto repetido: recusa as bancas")]
    public void BancaComIdRepetido_ProdutoRepetido_RecusaAsBancas()
    {
        Result<EnvelopeReidratado> resultado = ReidratarComEnvelopeAdulterado(envelope =>
        {
            RepetirOIdDaBanca(PrimeiraEtapa(envelope));
            RepetirOProduto(PrimeiraEtapa(envelope));
        });

        ConferirRecusaEm(resultado, "etapas[0].bancas");
    }

    [Fact(DisplayName = "Produto repetido e recurso ancorado em produto que não existe: recusa os produtos")]
    public void ProdutoRepetido_AncoraSemProduto_RecusaOsProdutos()
    {
        Result<EnvelopeReidratado> resultado = ReidratarComEnvelopeAdulterado(envelope =>
        {
            RepetirOProduto(PrimeiraEtapa(envelope));
            PrimeiraEtapa(envelope)["recursos"]![0]!["publicacaoDeReferenciaId"] = Guid.CreateVersion7().ToString();
        });

        ConferirRecusaEm(resultado, "etapas[0].publicacoesPrevistas");
    }

    private static void ConferirRecusaEm(Result<EnvelopeReidratado> resultado, string caminho, string? detalhe = null)
    {
        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be(ErrosCodecEnvelope.EnvelopeMalformado);
        resultado.Error.Message.Should().Contain($"'{caminho}'");
        if (detalhe is not null)
        {
            resultado.Error.Message.Should().Contain(detalhe);
        }
    }

    private static JsonObject PrimeiraEtapa(JsonObject envelope) => envelope["etapas"]!.AsArray()[0]!.AsObject();

    private static void InverterOPeriodo(JsonObject etapa)
    {
        DateTimeOffset inicio = new(2026, 3, 10, 12, 0, 0, TimeSpan.Zero);
        etapa["inicio"] = HashCanonicalComputer.SerializeInstantCanonical(inicio);
        etapa["fim"] = HashCanonicalComputer.SerializeInstantCanonical(inicio.AddDays(-1));
    }

    private static void DesordenarOsTiposDeDecisao(JsonObject etapa) =>
        etapa["tiposDeDecisao"] = new JsonArray("NOTA_DA_ETAPA", "ANALISE_DOCUMENTAL");

    private static void RepetirOIdDaBanca(JsonObject etapa)
    {
        JsonArray bancas = etapa["bancas"]!.AsArray();
        bancas[1]!["id"] = bancas[0]!["id"]!.GetValue<string>();
    }

    private static void RepetirOProduto(JsonObject etapa)
    {
        JsonArray produtos = etapa["publicacoesPrevistas"]!.AsArray();
        produtos[1]!["atoCodigo"] = produtos[0]!["atoCodigo"]!.GetValue<string>();
        produtos[1]!["papel"] = produtos[0]!["papel"]!.GetValue<string>();
    }
}
