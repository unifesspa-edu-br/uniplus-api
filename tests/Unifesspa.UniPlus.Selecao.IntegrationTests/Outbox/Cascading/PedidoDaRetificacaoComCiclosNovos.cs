namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Text.Json.Nodes;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.ProcessoComResultadosPreliminares;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.RetificacaoDeProcessoPublicadoDeTeste;

/// <summary>
/// O pedido da retificação sobre o documento da versão vigente, com o ETag que ele leu, e os itens de <c>ciclosNovos</c> que os testes
/// declaram. O corpo é um <see cref="JsonObject"/> que o teste muda antes de enviar: ausente, nulo e vazio são pedidos diferentes de montar.
/// </summary>
internal sealed record PedidoDaRetificacaoComCiclosNovos(Guid ProcessoId, JsonObject Corpo, string ETag)
{
    internal const string Preliminar = "PRELIMINAR";
    internal const string Definitivo = "DEFINITIVO";

    /// <summary>Lê a versão vigente e leva o fim da primeira fase <paramref name="diasNoFimDaFase"/> dias adiante; zero deixa o documento sem mudança.</summary>
    internal static async Task<PedidoDaRetificacaoComCiclosNovos> DaVersaoVigenteAsync(ProcessoComResultadosPreliminares processo, int diasNoFimDaFase)
    {
        ArgumentNullException.ThrowIfNull(processo);
        (JsonObject configuracao, string etag) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(processo.Client, processo.ProcessoId);
        if (diasNoFimDaFase != 0)
        {
            MudarOFimDaPrimeiraFase(configuracao, diasNoFimDaFase);
        }

        JsonObject corpo = CorpoDa(await processo.NovoDocumentoAsync());
        corpo["configuracao"] = configuracao;

        return new(processo.ProcessoId, corpo, etag);
    }

    internal static JsonObject PreliminarDaFase() => Ciclo(ChaveDaFase, null, TipoDaFase, Preliminar);

    internal static JsonObject DefinitivoDaFase() => Ciclo(ChaveDaFase, null, TipoDaFase, Definitivo);

    internal static JsonObject PreliminarDaEtapa() => Ciclo(null, ChaveDaEtapa, TipoDaEtapa, Preliminar);

    /// <summary>Um item de <c>ciclosNovos</c> só com as propriedades que têm valor: a que está nula não vai no pedido.</summary>
    internal static JsonObject Ciclo(string? faseChave, string? etapaChave, string? atoCodigo, string? papel)
    {
        JsonObject ciclo = [];
        Acrescentar(ciclo, "faseChave", faseChave);
        Acrescentar(ciclo, "etapaChave", etapaChave);
        Acrescentar(ciclo, "atoCodigo", atoCodigo);
        Acrescentar(ciclo, "papel", papel);

        return ciclo;
    }

    internal static JsonArray Lista(params JsonNode?[] itens)
    {
        JsonArray lista = [];
        foreach (JsonNode? item in itens)
        {
            lista.Add(item);
        }

        return lista;
    }

    /// <summary>Declara os ciclos novos e devolve o mesmo pedido.</summary>
    internal PedidoDaRetificacaoComCiclosNovos Declarando(params JsonNode?[] ciclos)
    {
        Corpo["ciclosNovos"] = Lista(ciclos);

        return this;
    }

    internal async Task<HttpResponseMessage> EnviarAsync(HttpClient client, string? chaveDeIdempotencia = null)
    {
        ArgumentNullException.ThrowIfNull(client);
        using HttpRequestMessage requisicao = EnvioUnicoDaRetificacaoDeTeste.PedidoCom(
            ProcessoId, Corpo, ETag, chaveDeIdempotencia ?? Guid.CreateVersion7().ToString("N"));

        return await client.SendAsync(requisicao);
    }

    private static void Acrescentar(JsonObject ciclo, string nome, string? valor)
    {
        if (valor is not null)
        {
            ciclo[nome] = valor;
        }
    }
}
