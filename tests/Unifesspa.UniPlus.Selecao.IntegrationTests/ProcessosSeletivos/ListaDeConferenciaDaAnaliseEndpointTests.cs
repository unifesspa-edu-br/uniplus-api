namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.ParecerDosDocumentos;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.ApoioDoBloqueioDaBanca;

/// <summary>A escolha da lista de conferência pelas rotas do host real, sobre a fase de um processo publicado.</summary>
[Collection(CascadingCollection.Name)]
public sealed class ListaDeConferenciaDaAnaliseEndpointTests(CascadingFixture fixture)
{
    private const string Erro = "uniplus.selecao.cadastro_de_bancas.";

    [Fact(DisplayName = "A lista escolhida aparece na análise com os itens, quem escolheu e a revisão devolvida")]
    public async Task Escolher_ApareceNaConsulta()
    {
        using HttpClient cliente = fixture.Factory.CreateClient();
        (CenarioDasFormasDeEncaminhamento cenario, string conta) = await CriarAsync(cliente);
        Guid lista = await ListaNoCadastroAsync(cenario);

        using HttpResponseMessage escolhida = await EscolherAsync(cenario, conta, Rota(cenario, cenario.PrimeiraDocumental), lista, "\"0\"");

        escolhida.StatusCode.Should().Be(HttpStatusCode.NoContent, await escolhida.Content.ReadAsStringAsync());
        JsonElement analise = await AnaliseAsync(cenario, conta, cenario.PrimeiraDocumental);
        JsonElement lida = analise.GetProperty("listaDeConferencia");
        (lida.GetProperty("origem").GetProperty("codigo").GetString(), lida.GetProperty("listaId").GetGuid(),
            lida.GetProperty("escolhidaPorNome").GetString(), analise.GetProperty("etagDaListaDeConferencia").GetString())
            .Should().Be(("ESCOLHIDA_PELA_UNIDADE", lista, CenarioDasFormasDeEncaminhamento.NomeDeQuemDefine, escolhida.Headers.ETag!.ToString()));
        TextosDe(lida).Should().Equal("Documento legível", "Documento assinado");
    }

    private sealed record TrocaDaLista(
        CenarioDasFormasDeEncaminhamento Unidade, string Conta, string Rota, string Revisao, Guid ListaNova);

    [Fact(DisplayName = "A troca da lista no meio da conclusão do parecer mantém as marcações e a lista lida na escolha anterior")]
    public async Task Escolher_DuranteAConclusaoDoParecer()
    {
        using HttpClient cliente = fixture.Factory.CreateClient();
        await using ParecerPelaRotaDeTeste parecer = await ParecerPelaRotaDeTeste.CriarAsync(fixture, naBancaCadastrada: true);
        TrocaDaLista troca = await EscolherAPrimeiraListaAsync(cliente, parecer);
        CadastroParaParecer cadastro = await parecer.NovoCadastroAsync(parecer.Designacao);

        using HttpResponseMessage concluido = await ConcluirDuranteATrocaAsync(parecer, cadastro, troca);

        concluido.StatusCode.Should().Be(HttpStatusCode.Created, await concluido.Content.ReadAsStringAsync());
        await ConferirGravadoNaPrimeiraListaAsync(parecer, cadastro);
        await ConferirConsultaDepoisDaTrocaAsync(parecer, cadastro);
    }

    // A primeira lista é escolhida para a análise; a segunda fica só no cadastro, para a troca.
    private async Task<TrocaDaLista> EscolherAPrimeiraListaAsync(HttpClient cliente, ParecerPelaRotaDeTeste parecer)
    {
        CenarioDasFormasDeEncaminhamento unidade = new(fixture, cliente);
        string conta = await unidade.ContaComAsync(PermissaoSelecao.BancasConsultar, PermissaoSelecao.BancasDesignar);
        CenarioDeCadastrosDaBanca banca = parecer.Leitura.Cenario;
        string rota = LeituraPelaRotaDeTeste.RotaDe(banca.ProcessoId, banca.Banca.FaseId, banca.Banca.EtapaId!.Value,
            banca.PrimeiraDaAnalise, "lista-de-conferencia");
        using HttpResponseMessage escolhida = await EscolherAsync(unidade, conta, rota, await ListaNoCadastroAsync(unidade), "\"0\"");
        escolhida.StatusCode.Should().Be(HttpStatusCode.NoContent, await escolhida.Content.ReadAsStringAsync());
        Guid nova = await ListaNoCadastroAsync(unidade, [new("legivel", "Documento sem rasura"), new("datado", "Documento com data")]);
        return new(unidade, conta, rota, escolhida.Headers.ETag!.ToString(), nova);
    }

    private async Task<HttpResponseMessage> ConcluirDuranteATrocaAsync(
        ParecerPelaRotaDeTeste parecer, CadastroParaParecer cadastro, TrocaDaLista troca)
    {
        await using WebApplicationFactory<HostAssemblyMarker> host = ComEsperaLongaPeloBloqueio();
        string etag = await parecer.ETagAsync(cadastro);
        object corpo = parecer.CorpoIndeferido(cadastro, "O documento exigido não foi apresentado.",
            new { chave = "legivel", resposta = "ATENDIDO" }, new { chave = "assinado", resposta = "NAO_ATENDIDO" });
        return await DisputaPelaRotaDeTeste.ComOCadastroRetidoAsync(fixture, parecer.Leitura.Cenario.Banca.BancaId, cadastro.AvaliacaoId,
            () => parecer.RegistrarAsync(cadastro, corpo, etag, host: host),
            () => TrocarAsync(parecer, cadastro, troca));
    }

    // O pedido do parecer espera pelo teste mais do que o limite configurado na aplicação.
    private WebApplicationFactory<HostAssemblyMarker> ComEsperaLongaPeloBloqueio() => fixture.Factory.WithWebHostBuilder(
        static builder => builder.ConfigureTestServices(static servicos =>
            servicos.AdicionarServicoDeTeste(
                ServiceDescriptor.Singleton(Options.Create(new TravaDoProcessoOptions { EsperaMaxima = EsperaMaxima })))));

    // A troca é confirmada com o parecer ainda por gravar.
    private static async Task TrocarAsync(ParecerPelaRotaDeTeste parecer, CadastroParaParecer cadastro, TrocaDaLista troca)
    {
        using HttpResponseMessage trocada = await EscolherAsync(
            troca.Unidade, troca.Conta, troca.Rota, troca.ListaNova, troca.Revisao);
        trocada.StatusCode.Should().Be(HttpStatusCode.NoContent, await trocada.Content.ReadAsStringAsync());
        (await parecer.PareceresAsync(cadastro)).Should().Be(0);
    }

    private async Task ConferirGravadoNaPrimeiraListaAsync(ParecerPelaRotaDeTeste parecer, CadastroParaParecer cadastro)
    {
        UniPlusDbContext banco = parecer.Leitura.Cenario.Designacoes.Contexto;
        Guid[] escolhas = await banco.EscolhasDaListaDeConferencia.AsNoTracking()
            .Where(escolha => escolha.ProcessoSeletivoId == parecer.Leitura.Cenario.ProcessoId)
            .OrderBy(static escolha => escolha.Numero).Select(static escolha => escolha.Id).ToArrayAsync();

        ConteudoDasMarcacoes gravadas = await MarcacoesGravadasAsync(banco, cadastro);

        escolhas.Should().HaveCount(2);
        gravadas.EscolhaDaListaId.Should().Be(escolhas[0]);
        gravadas.Marcacoes.Should().Equal(
            new MarcacaoConferida("legivel", RespostaDaConferencia.Atendido),
            new MarcacaoConferida("assinado", RespostaDaConferencia.NaoAtendido));
    }

    private async Task<ConteudoDasMarcacoes> MarcacoesGravadasAsync(UniPlusDbContext banco, CadastroParaParecer cadastro)
    {
        ParecerDaBanca gravado = await banco.PareceresDaBanca.AsNoTracking()
            .SingleAsync(item => item.AvaliacaoId == cadastro.AvaliacaoId);
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        return await escopo.ServiceProvider.GetRequiredService<ICifradorDoParecer>()
            .DecifrarMarcacoesAsync(gravado.Id, gravado.Marcacoes, CancellationToken.None);
    }

    // O parecer mostra os textos da primeira lista; os itens a conferir já são os da segunda, sem resposta herdada.
    private static async Task ConferirConsultaDepoisDaTrocaAsync(ParecerPelaRotaDeTeste parecer, CadastroParaParecer cadastro)
    {
        JsonElement aberto = await parecer.Leitura.CorpoAsync(
            LeituraPelaRotaDeTeste.Cadastro(cadastro.AvaliacaoId), "cadastro-da-banca-aberto");

        aberto.GetProperty("parecerVigente").GetProperty("marcacoes").EnumerateArray()
            .Select(static item => (item.GetProperty("chave").GetString(), item.GetProperty("texto").GetString(),
                item.GetProperty("resposta").GetString()))
            .Should().Equal(("legivel", "Documento legível", "ATENDIDO"), ("assinado", "Documento assinado", "NAO_ATENDIDO"));
        aberto.GetProperty("itensDeConferencia").EnumerateArray()
            .Select(static item => (item.GetProperty("texto").GetString(), item.TryGetProperty("resposta", out _)))
            .Should().Equal(("Documento sem rasura", false), ("Documento com data", false));
    }

    private static IEnumerable<string?> TextosDe(JsonElement lista) =>
        lista.GetProperty("itens").EnumerateArray().Select(static item => item.GetProperty("texto").GetString());

    [Fact(DisplayName = "A análise da etapa também recebe a lista, pela rota da etapa")]
    public async Task Escolher_NaEtapa()
    {
        using HttpClient cliente = fixture.Factory.CreateClient();
        CenarioDasFormasDeEncaminhamento cenario = await CenarioDasFormasDeEncaminhamento.CriarAsync(fixture, cliente, comBancaNaEtapa: true);
        string conta = await cenario.ContaComAsync(PermissaoSelecao.BancasConsultar, PermissaoSelecao.BancasDesignar);
        (Guid etapa, Guid banca) = cenario.DaEtapa;
        string rota = $"/api/selecao/processos-seletivos/{cenario.ProcessoId}/fases/{cenario.FaseId}/etapas/{etapa}/bancas/{banca}/lista-de-conferencia";

        using HttpResponseMessage escolhida = await EscolherAsync(cenario, conta, rota, await ListaNoCadastroAsync(cenario), "\"0\"");

        escolhida.StatusCode.Should().Be(HttpStatusCode.NoContent, await escolhida.Content.ReadAsStringAsync());
        (await AnaliseAsync(cenario, conta, banca)).GetProperty("etagDaListaDeConferencia").GetString().Should().Be("\"1\"");
    }

    [Theory(DisplayName = "Cada recusa da escolha sai com o código do contrato")]
    [InlineData(null, 428, Erro + "revisao_nao_informada")]
    [InlineData("*", 428, Erro + "revisao_nao_informada")]
    [InlineData("sem-aspas", 400, "uniplus.selecao.precondicao_malformada")]
    [InlineData("\"7\"", 412, Erro + "desatualizado")]
    [InlineData("\"0\"", 422, Erro + "lista_de_conferencia_indisponivel")]
    public async Task Escolher_Recusada(string? ifMatch, int status, string codigo)
    {
        using HttpClient cliente = fixture.Factory.CreateClient();
        (CenarioDasFormasDeEncaminhamento cenario, string conta) = await CriarAsync(cliente);

        using HttpResponseMessage resposta = await EscolherAsync(
            cenario, conta, Rota(cenario, cenario.PrimeiraDocumental), Guid.CreateVersion7(), ifMatch);

        await ConferirRecusaAsync(resposta, status, codigo);
    }

    [Fact(DisplayName = "Quem só consulta as bancas recebe o não encontrado ao escolher a lista")]
    public async Task Escolher_SoComConsulta_NaoEncontrada()
    {
        using HttpClient cliente = fixture.Factory.CreateClient();
        CenarioDasFormasDeEncaminhamento cenario = await CenarioDasFormasDeEncaminhamento.CriarAsync(fixture, cliente);
        string conta = await cenario.ContaComAsync(PermissaoSelecao.BancasConsultar);

        using HttpResponseMessage resposta = await EscolherAsync(
            cenario, conta, Rota(cenario, cenario.PrimeiraDocumental), Guid.CreateVersion7(), "\"0\"");

        await ConferirRecusaAsync(resposta, 404, "uniplus.selecao.banca.nao_encontrada");
    }

    private async Task<(CenarioDasFormasDeEncaminhamento Cenario, string Conta)> CriarAsync(HttpClient cliente)
    {
        CenarioDasFormasDeEncaminhamento cenario = await CenarioDasFormasDeEncaminhamento.CriarAsync(fixture, cliente);
        return (cenario, await cenario.ContaComAsync(PermissaoSelecao.BancasConsultar, PermissaoSelecao.BancasDesignar));
    }

    private static async Task<Guid> ListaNoCadastroAsync(
        CenarioDasFormasDeEncaminhamento cenario, IReadOnlyList<ItemDaListaDeclarado>? itens = null)
    {
        ListaDeConferencia lista = ListaDeConferencia.Criar($"LISTA_{Guid.NewGuid():N}".ToUpperInvariant(), "Lista fictícia", null,
            itens ?? [new("legivel", "Documento legível"), new("assinado", "Documento assinado")]).Value!;
        await using UniPlusDbContext contexto = cenario.CriarContexto();
        contexto.Add(lista);
        await contexto.SaveChangesAsync();
        return lista.Id;
    }

    private static string Rota(CenarioDasFormasDeEncaminhamento cenario, Guid banca) =>
        $"/api/selecao/processos-seletivos/{cenario.ProcessoId}/fases/{cenario.FaseId}/bancas/{banca}/lista-de-conferencia";

    private static Task<HttpResponseMessage> EscolherAsync(
        CenarioDasFormasDeEncaminhamento cenario, string conta, string rota, Guid lista, string? ifMatch) =>
        cenario.EnviarAsync(HttpMethod.Put, rota, conta, pedido =>
        {
            if (ifMatch is not null) pedido.Headers.TryAddWithoutValidation("If-Match", ifMatch);
            pedido.Content = JsonContent.Create(new { listaDeConferenciaId = lista });
        });

    private static async Task<JsonElement> AnaliseAsync(CenarioDasFormasDeEncaminhamento cenario, string conta, Guid primeiraBanca)
    {
        using HttpResponseMessage lista = await cenario.ConsultarAsync(cenario.RotaDaLista, conta);
        return (await CorpoAsync(lista)).GetProperty("analises").EnumerateArray()
            .Single(analise => analise.GetProperty("bancaDeclaradaId").GetGuid() == primeiraBanca);
    }

    private static async Task ConferirRecusaAsync(HttpResponseMessage resposta, int status, string codigo)
    {
        JsonElement corpo = await CorpoAsync(resposta);
        ((int)resposta.StatusCode).Should().Be(status, corpo.GetRawText());
        corpo.GetProperty("code").GetString().Should().Be(codigo);
    }

    private static async Task<JsonElement> CorpoAsync(HttpResponseMessage resposta)
    {
        using JsonDocument documento = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        return documento.RootElement.Clone();
    }
}
