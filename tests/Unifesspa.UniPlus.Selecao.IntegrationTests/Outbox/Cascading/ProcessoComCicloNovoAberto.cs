namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.PedidoDaRetificacaoComCiclosNovos;

/// <summary>
/// Um processo publicado em que o resultado preliminar da fase já saiu no ciclo 1 e uma retificação, pelo endpoint, prorrogou a
/// fase e declarou o ciclo novo dele: o preliminar volta a ser esperado, no ciclo 2. Reúne o que os testes do ciclo novo repetem:
/// retificar de novo, publicar um item, consultar os itens previstos e os atos.
/// </summary>
internal sealed class ProcessoComCicloNovoAberto
{
    private const int DiasDeProrrogacao = 10;

    private ProcessoComCicloNovoAberto(ProcessoComResultadosPreliminares processo, Guid publicacaoDoCicloUm)
    {
        Processo = processo;
        PublicacaoDoCicloUm = publicacaoDoCicloUm;
    }

    internal ProcessoComResultadosPreliminares Processo { get; }

    /// <summary>O ato do preliminar da fase publicado no ciclo 1.</summary>
    internal Guid PublicacaoDoCicloUm { get; }

    internal Guid PreliminarDaFase => Processo.Itens.PreliminarDaFase;

    internal Guid DefinitivoDaFase => Processo.Itens.DefinitivoDaFase;

    /// <summary>As leituras e publicações deste apoio sobre um processo que já está com o ciclo novo aberto.</summary>
    internal static ProcessoComCicloNovoAberto Sobre(ProcessoComResultadosPreliminares processo, Guid publicacaoDoCicloUm) =>
        new(processo, publicacaoDoCicloUm);

    internal ProcessoComCicloNovoAberto Por(HttpClient client) => new(Processo.Por(client), PublicacaoDoCicloUm);

    internal static async Task<ProcessoComCicloNovoAberto> CriarAsync(CascadingFixture fixture, string nome)
    {
        ProcessoComResultadosPreliminares processo = await ProcessoComResultadosPreliminares.PublicadoAsync(fixture, nome);
        Guid publicacaoDoCicloUm = await processo.PublicarOItemAsync(processo.Itens.PreliminarDaFase);
        ProcessoComCicloNovoAberto cenario = new(processo, publicacaoDoCicloUm);
        await cenario.RetificarDeclarandoOCicloNovoAsync("001/2026-R1");

        return cenario;
    }

    /// <summary>Retifica prorrogando a fase e declarando o ciclo novo do preliminar da fase; a resposta esperada é 204.</summary>
    internal async Task RetificarDeclarandoOCicloNovoAsync(string numero)
    {
        PedidoDaRetificacaoComCiclosNovos pedido = (await DaVersaoVigenteAsync(Processo, DiasDeProrrogacao)).Declarando(PreliminarDaFase());

        await EnviarAsync(pedido, numero);
    }

    /// <summary>Retifica sem mudar o documento nem declarar ciclo: o pedido de uma versão que só repete o que já valia.</summary>
    internal async Task RetificarSemDeclararAsync(string numero) =>
        await EnviarAsync(await DaVersaoVigenteAsync(Processo, diasNoFimDaFase: 0), numero);

    /// <summary>Publica o item pelo endpoint, com documento próprio e chave de idempotência nova.</summary>
    internal async Task<HttpResponseMessage> PublicarAsync(Guid itemId) =>
        await PublicarProdutoDoEditalEndpointTests.PublicarAsync(Processo.Client, Processo.ProcessoId, itemId, await Processo.DocumentoDoItemAsync());

    internal async Task<ItemPrevistoLido> ItemAsync(Guid itemId)
    {
        JsonElement itens = await PublicarProdutoDoEditalEndpointTests.ConsultarItensAsync(Processo.Client, Processo.ProcessoId);
        JsonElement item = itens.GetProperty("fases").EnumerateArray()
            .SelectMany(static fase => fase.GetProperty("produtos").EnumerateArray())
            .Single(produto => produto.GetProperty("id").GetGuid() == itemId);

        return ItemPrevistoLido.De(item);
    }

    internal async Task<IReadOnlyList<AtoLido>> AtosAsync() =>
        [.. (await PublicarAtoAvulsoEndpointTests.ConsultarAtosAsync(Processo.Client, Processo.ProcessoId)).Select(AtoLido.De)];

    /// <summary>Os atos originais do item no ciclo dado, contados no banco.</summary>
    internal async Task<int> ContarOriginaisDoCicloAsync(Guid itemId, int ciclo)
    {
        string chave = (await Processo.IdentidadeAsync(itemId)).Chave;
        await using AsyncServiceScope escopo = Processo.Api.Services.CreateAsyncScope();

        return await escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>().AtosDoProcesso.AsNoTracking()
            .CountAsync(ato => ato.ProcessoSeletivoId == Processo.ProcessoId && ato.ItemDoEdital == chave
                && ato.AtoCorrigidoId == null && ato.CicloDoItem == ciclo);
    }

    private async Task EnviarAsync(PedidoDaRetificacaoComCiclosNovos pedido, string numero)
    {
        pedido.Corpo["numero"] = numero;
        using HttpResponseMessage resposta = await pedido.EnviarAsync(Processo.Client);

        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
    }
}
