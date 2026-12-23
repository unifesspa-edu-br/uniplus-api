namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;
using Unifesspa.UniPlus.Autorizacao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.PublicarProdutoDoEditalEndpointTests;

/// <summary>
/// A publicação de um item previsto cabe a quem tem a permissão de publicar os documentos da fase na unidade da fase, de
/// ponta a ponta contra o host real: a permissão de publicar o edital na unidade dona não basta, e quem não pode publicar
/// não distingue o item que existe do que não existe. O arquivo do ato é enviado de verdade, pela rota da fase.
/// </summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "OutboxCapability")]
[Trait("Category", "OutboxCascading")]
public sealed class PublicacaoDoItemNaUnidadeDaFaseEndpointTests : IClassFixture<MinioContainerFixture>, IAsyncLifetime
{
    private const string NaDona = "leandro.viana";
    private const string NaFase = "betina.neves";
    private const string Inscrita = "caroline.lima";
    private const string TipoDaConvocacao = "CONVOCACAO";
    private const string NaoEncontrada = "uniplus.selecao.ato_do_processo.produto_nao_declarado";

    private readonly CascadingFixture _fixture;
    private readonly EnvioPelaUnidadeDaFaseDeTeste _envio;

    public PublicacaoDoItemNaUnidadeDaFaseEndpointTests(CascadingFixture fixture, MinioContainerFixture minio)
    {
        ArgumentNullException.ThrowIfNull(fixture);

        _fixture = fixture;
        _envio = new EnvioPelaUnidadeDaFaseDeTeste(fixture, minio, "uniplus-ato-do-item");
    }

    private IServiceProvider Servicos => _fixture.Factory.Services;

    public async Task InitializeAsync()
    {
        await _envio.PrepararAsync();
        foreach (string contaId in new[] { NaDona, NaFase, Inscrita })
        {
            await ConcessoesDeTeste.RemoverDaPessoaAsync(Servicos, contaId);
        }
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact(DisplayName = "O CEPS, dono do processo e responsável pela fase, publica o item da própria fase")]
    public async Task Ceps_PublicaOItemDaPropriaFase()
    {
        ProcessoComResultadosPreliminares processo = await ProcessoComResultadosPreliminares.PublicadoAsync(
            _fixture, nameof(Ceps_PublicaOItemDaPropriaFase), ajustar: static o => o with { UnidadeAdministradoraOrigemId = UnidadesDeTeste.Ceps.OrigemId });
        await ConcederAsync(NaFase, UnidadesDeTeste.Ceps.OrigemId, PermissaoSelecao.DocumentosDaFasePublicar);

        using HttpResponseMessage resposta = await EnviarEPublicarAsync(processo, processo.Itens.PreliminarDaFase);

        resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
    }

    [Fact(DisplayName = "A unidade da fase, que não é a dona, publica o item da fase, o da etapa e a convocação sem papel da habilitação")]
    public async Task UnidadeDaFase_PublicaOsItensDaFaseEDaEtapa()
    {
        ProcessoComResultadosPreliminares processo = await DaCgaAsync(nameof(UnidadeDaFase_PublicaOsItensDaFaseEDaEtapa));
        await ConcederAsync(NaFase, UnidadesDeTeste.Cga.OrigemId, PermissaoSelecao.DocumentosDaFasePublicar);
        Guid[] itens = [processo.Itens.PreliminarDaFase, processo.Itens.PreliminarDaEtapa, await ConvocacaoAsync(processo)];

        foreach (Guid item in itens)
        {
            using HttpResponseMessage resposta = await EnviarEPublicarAsync(processo, item);
            resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
        }
    }

    [Fact(DisplayName = "O ato do item da fase e o da etapa saem em nome da unidade da fase, e o documento continua no endereço da unidade do processo")]
    public async Task AtoDoItem_SaiEmNomeDaUnidadeDaFase()
    {
        ProcessoComResultadosPreliminares processo = await DaCgaAsync(nameof(AtoDoItem_SaiEmNomeDaUnidadeDaFase));
        await ConcederAsync(NaFase, UnidadesDeTeste.Cga.OrigemId, PermissaoSelecao.DocumentosDaFasePublicar);

        foreach (Guid item in new[] { processo.Itens.PreliminarDaFase, processo.Itens.PreliminarDaEtapa })
        {
            using HttpResponseMessage resposta = await EnviarEPublicarAsync(processo, item);
            resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
            Guid atoId = (await resposta.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("atoId").GetGuid();
            (await AtoNoRegistroCentral.LerAsync(processo.Api, atoId)).Orgao.Should().Be(UnidadesDeTeste.Cga.Sigla);
            (await EnderecoDaUnidadeNoAcervoAsync(atoId)).Should().Be("ceps");
        }
    }

    [Fact(DisplayName = "A decisão é da permissão, e não do nome do perfil: outro perfil que a reúna, na unidade da fase, publica")]
    public async Task PermissaoPorOutroPerfil_Publica()
    {
        const string PerfilDePublicacao = "Publicação de documentos da fase";
        ProcessoComResultadosPreliminares processo = await DaCgaAsync(nameof(PermissaoPorOutroPerfil_Publica));
        Guid perfil = await ConcessoesDeTeste.CriarPerfilAsync(
            Servicos, PermissaoSelecao.BancasConsultar.Codigo, PermissaoSelecao.DocumentosDaFasePublicar.Codigo);
        (await NomeDoPerfilAsync(perfil)).Should().NotBe(PerfilDePublicacao);
        await ConcessoesDeTeste.ConcederAsync(Servicos, NaFase, perfil, EscopoDaConcessao.DaUnidade(UnidadesDeTeste.Cga.OrigemId));

        using HttpResponseMessage resposta = await EnviarEPublicarAsync(processo, processo.Itens.PreliminarDaFase);

        resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
    }

    [Fact(DisplayName = "Quem só publica o edital, na unidade dona, recebe no item existente o mesmo 404 do item e do processo inexistentes")]
    public async Task SoPublicarOEditalNaDona_MesmaRecusaDoInexistente()
    {
        ProcessoComResultadosPreliminares processo = await DaCgaAsync(nameof(SoPublicarOEditalNaDona_MesmaRecusaDoInexistente));
        await ConcederAsync(NaDona, await UnidadeDonaAsync(processo.ProcessoId), PermissaoSelecao.ProcessosPublicar);
        Guid documento = await EnviadoPelaFaseAsync(processo, UnidadesDeTeste.Cga);

        using HttpResponseMessage existente = await EnviarAsync(processo.Client, NaDona, (processo.ProcessoId, processo.Itens.PreliminarDaFase), documento);
        using HttpResponseMessage inexistente = await EnviarAsync(processo.Client, NaDona, (processo.ProcessoId, Guid.CreateVersion7()), documento);
        using HttpResponseMessage semProcesso = await EnviarAsync(processo.Client, NaDona, (Guid.CreateVersion7(), processo.Itens.PreliminarDaFase), documento);

        await PublicarAtoAvulsoEndpointTests.ExigirProblemaAsync(existente, NaoEncontrada, HttpStatusCode.NotFound);
        string recusa = await CorpoSemOQueVariaPorPedidoAsync(existente);
        (await CorpoSemOQueVariaPorPedidoAsync(inexistente)).Should().Be(recusa);
        (await CorpoSemOQueVariaPorPedidoAsync(semProcesso)).Should().Be(recusa);
    }

    [Fact(DisplayName = "Quem publica na unidade da fase não retifica o edital")]
    public async Task UnidadeDaFase_NaoRetifica()
    {
        ProcessoComResultadosPreliminares processo = await DaCgaAsync(nameof(UnidadeDaFase_NaoRetifica));
        await ConcederAsync(NaFase, UnidadesDeTeste.Cga.OrigemId, PermissaoSelecao.DocumentosDaFasePublicar);
        using HttpRequestMessage pedido = EnvioPelaUnidadeDaFaseDeTeste.Pedido(
            HttpMethod.Post, NaFase, $"/api/selecao/processos-seletivos/{processo.ProcessoId}/retificacoes", new { });

        using HttpResponseMessage resposta = await processo.Client.SendAsync(pedido);

        await PublicarAtoAvulsoEndpointTests.ExigirProblemaAsync(resposta, "uniplus.selecao.processo_seletivo.nao_encontrado", HttpStatusCode.NotFound);
    }

    [Fact(DisplayName = "Quem tem a permissão na unidade da fase e está inscrito no processo recebe 403")]
    public async Task InscritaNoProcesso_403()
    {
        ProcessoComResultadosPreliminares processo = await DaCgaAsync(nameof(InscritaNoProcesso_403));
        await ConcederAsync(Inscrita, UnidadesDeTeste.Cga.OrigemId, PermissaoSelecao.DocumentosDaFasePublicar);
        Guid documento = await _envio.EnviarParaOItemAsync(Inscrita, processo.ProcessoId, processo.Itens.PreliminarDaFase);
        await AcessoAFaseDoProcessoEndpointTests.InscreverAsync(Servicos, processo.ProcessoId, await VersaoAsync(processo.ProcessoId), Inscrita);

        using HttpResponseMessage resposta = await EnviarAsync(processo.Client, Inscrita, (processo.ProcessoId, processo.Itens.PreliminarDaFase), documento);

        resposta.StatusCode.Should().Be(HttpStatusCode.Forbidden, await resposta.Content.ReadAsStringAsync());
    }

    [Fact(DisplayName = "Com o registro de acesso indisponível, a recusa da publicação do item responde 503")]
    public async Task RegistroIndisponivel_503()
    {
        ProcessoComResultadosPreliminares processo = await DaCgaAsync(nameof(RegistroIndisponivel_503));
        Guid documento = await EnviadoPelaFaseAsync(processo, UnidadesDeTeste.Cga);
        await using WebApplicationFactory<HostAssemblyMarker> comFalha = _fixture.Factory.WithWebHostBuilder(static construtor =>
            construtor.ConfigureServices(static servicos => servicos.TrocarServicoDeTeste(
                ServiceDescriptor.Singleton<IRegistroOperacionalRestrito, AcessoAFaseDoProcessoEndpointTests.RegistroQueFalha>())));
        using HttpClient cliente = comFalha.CreateClient();

        using HttpResponseMessage resposta = await EnviarAsync(cliente, NaDona, (processo.ProcessoId, processo.Itens.PreliminarDaFase), documento);

        resposta.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable, await resposta.Content.ReadAsStringAsync());
    }

    [Fact(DisplayName = "A repetição com a mesma chave depois de revogada a concessão recebe 404, e não a resposta guardada")]
    public async Task RepeticaoDepoisDaRevogacao_404()
    {
        ProcessoComResultadosPreliminares processo = await DaCgaAsync(nameof(RepeticaoDepoisDaRevogacao_404));
        (Guid, Guid) alvo = (processo.ProcessoId, processo.Itens.PreliminarDaFase);
        Guid documento = await EnviadoPelaFaseAsync(processo, UnidadesDeTeste.Cga);
        string chave = Guid.CreateVersion7().ToString("N");
        using HttpResponseMessage primeira = await EnviarAsync(processo.Client, NaFase, alvo, documento, chave);
        primeira.StatusCode.Should().Be(HttpStatusCode.Created, await primeira.Content.ReadAsStringAsync());
        await ConcessoesDeTeste.RemoverDaPessoaAsync(Servicos, NaFase);

        using HttpResponseMessage repeticao = await EnviarAsync(processo.Client, NaFase, alvo, documento, chave);

        await PublicarAtoAvulsoEndpointTests.ExigirProblemaAsync(repeticao, NaoEncontrada, HttpStatusCode.NotFound);
    }

    [Fact(DisplayName = "A concessão revogada enquanto a publicação espera o bloqueio faz a publicação ser recusada, sem gravar o ato")]
    public async Task ConcessaoRevogadaEnquantoEsperaOBloqueio_Recusa()
    {
        await using CenarioDaPublicacaoConcorrenteComARetificacao cenario = await CenarioDaPublicacaoConcorrenteComARetificacao.CriarAsync(
            _fixture, nameof(ConcessaoRevogadaEnquantoEsperaOBloqueio_Recusa));
        Guid documento = await EnviadoPelaFaseAsync(cenario.Processo, UnidadesDeTeste.Ceps);
        (Task<Result> retificacao, int pidDaRetificacao) = await RetificarSegurandoAConfirmacaoAsync(cenario);

        Task<HttpResponseMessage> publicacao = EnviarAsync(
            cenario.Cliente, NaFase, (cenario.Processo.ProcessoId, cenario.Processo.Itens.PreliminarDaFase), documento);
        await cenario.AguardarOutraOperacaoEsperandoAsync(pidDaRetificacao);
        await ConcessoesDeTeste.RemoverDaPessoaAsync(Servicos, NaFase);
        cenario.RetencaoDaRetificacao.Liberar();
        (await retificacao).IsSuccess.Should().BeTrue();
        using HttpResponseMessage resposta = await publicacao;
        await PublicarAtoAvulsoEndpointTests.ExigirProblemaAsync(resposta, NaoEncontrada, HttpStatusCode.NotFound);
        (await ApoioDasRecusasJuntasDosAtos.ContarAtosDoProcessoAsync(cenario.Processo.Api, cenario.Processo.ProcessoId)).Should().Be(2, "só a abertura e a retificação estão registradas");
    }

    private static async Task<(Task<Result> Retificacao, int PidDaConexao)> RetificarSegurandoAConfirmacaoAsync(
        CenarioDaPublicacaoConcorrenteComARetificacao cenario)
    {
        Guid documento = await cenario.Processo.NovoDocumentoAsync();
        cenario.RetencaoDaRetificacao.Armar(cenario.Processo.ProcessoId, ComportamentoNaConfirmacao.Reter);
        Task<Result> retificacao = cenario.RetificarAsync(documento, declarandoOCicloNovo: false);
        Task<ConteudoDaTransacaoDaRetificacao> retida = cenario.RetencaoDaRetificacao.AguardarObservadoAsync();
        await Task.WhenAny(retida, retificacao);
        retificacao.IsCompleted.Should().BeFalse("a retificação devia parar na confirmação");

        return (retificacao, (await retida).PidDaConexao);
    }

    /// <summary>O processo cujas fases são da CGA e cuja unidade dona é outra, com a convocação, sem papel, na fase de habilitação.</summary>
    private async Task<ProcessoComResultadosPreliminares> DaCgaAsync(string nome)
    {
        await TiposDeAtoSeeder.SemearTiposAsync(Servicos, [(TipoDaConvocacao, "Convocação", false)]);

        return await ProcessoComResultadosPreliminares.PublicadoAsync(
            _fixture, nome, ajustar: static o => o with { UnidadeResponsavel = UnidadesDeTeste.Cga, FasesAdicionais = [Habilitacao()] });
    }

    private static FaseCronograma Habilitacao() => FaseCronograma.Criar(
        ChaveLocal.Criar("fase_habilitacao").Value!,
        FaseDoCronogramaPublicavelDeTeste.OrigemNoEdital("HABILITACAO"),
        new DecisoesDeCronogramaDaFase(
            2, new DateTimeOffset(2026, 2, 1, 0, 0, 0, TimeSpan.Zero), new DateTimeOffset(2026, 2, 28, 0, 0, 0, TimeSpan.Zero), UnidadesDeTeste.Cga),
        new PublicacoesDaFase([ProdutoDaFase.Criar(TipoDaConvocacao, papel: null)], RegraRecurso: null),
        bancasRequeridas: []).Value!;

    private static async Task<Guid> ConvocacaoAsync(ProcessoComResultadosPreliminares processo) =>
        (await ConsultarItensAsync(processo.Client, processo.ProcessoId)).GetProperty("fases").EnumerateArray()
            .SelectMany(static fase => fase.GetProperty("produtos").EnumerateArray())
            .Single(static produto => produto.GetProperty("tipoCodigo").GetString() == TipoDaConvocacao).GetProperty("id").GetGuid();

    private Task<Guid> ConcederAsync(string contaId, Guid unidade, PermissaoSelecao permissao) =>
        ConcessoesDeTeste.ConcederPermissoesNaUnidadeAsync(Servicos, contaId, unidade, permissao.Codigo);

    private async Task<Guid> UnidadeDonaAsync(Guid processoId)
    {
        await using AsyncServiceScope escopo = Servicos.CreateAsyncScope();
        return await escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>().ProcessosSeletivos.AsNoTracking()
            .Where(p => p.Id == processoId).Select(p => p.UnidadeAdministradoraOrigemId).SingleAsync();
    }

    private async Task<string> EnderecoDaUnidadeNoAcervoAsync(Guid atoId)
    {
        await using AsyncServiceScope escopo = Servicos.CreateAsyncScope();
        return await escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>().AtosDoProcesso.AsNoTracking()
            .Where(a => a.Id == atoId).Select(a => a.IdentificadorNoEnderecoWebDaUnidadeAdministradora).SingleAsync();
    }

    private async Task<string> NomeDoPerfilAsync(Guid perfilId)
    {
        await using AsyncServiceScope escopo = Servicos.CreateAsyncScope();
        return (await escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>().Perfis.AsNoTracking().SingleAsync(p => p.Id == perfilId)).Nome;
    }

    private async Task<Guid> VersaoAsync(Guid processoId)
    {
        await using AsyncServiceScope escopo = Servicos.CreateAsyncScope();
        return await escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>().VersoesConfiguracao.AsNoTracking()
            .Where(v => v.ProcessoSeletivoId == processoId).Select(v => v.Id).SingleAsync();
    }

    /// <summary>Dá a permissão na unidade da fase e envia o arquivo do resultado preliminar da fase.</summary>
    private async Task<Guid> EnviadoPelaFaseAsync(ProcessoComResultadosPreliminares processo, UnidadeResponsavelSnapshot unidadeDaFase)
    {
        await ConcederAsync(NaFase, unidadeDaFase.OrigemId, PermissaoSelecao.DocumentosDaFasePublicar);

        return await _envio.EnviarParaOItemAsync(NaFase, processo.ProcessoId, processo.Itens.PreliminarDaFase);
    }

    /// <summary>Envia o arquivo pela rota da fase do item e publica o item com ele, com a mesma conta.</summary>
    private async Task<HttpResponseMessage> EnviarEPublicarAsync(ProcessoComResultadosPreliminares processo, Guid itemId) =>
        await EnviarAsync(
            processo.Client, NaFase, (processo.ProcessoId, itemId), await _envio.EnviarParaOItemAsync(NaFase, processo.ProcessoId, itemId));

    private static async Task<HttpResponseMessage> EnviarAsync(
        HttpClient cliente, string contaId, (Guid ProcessoId, Guid ItemId) alvo, Guid documento, string? chave = null)
    {
        using HttpRequestMessage pedido = EnvioPelaUnidadeDaFaseDeTeste.Pedido(
            HttpMethod.Post, contaId, $"/api/selecao/processos-seletivos/{alvo.ProcessoId}/produtos-previstos/{alvo.ItemId}/publicacoes", chave: chave);
        pedido.Content = new OpcoesDaPublicacao().Corpo(documento);

        return await cliente.SendAsync(pedido);
    }

    internal static async Task<string> CorpoSemOQueVariaPorPedidoAsync(HttpResponseMessage resposta)
    {
        JsonObject corpo = JsonNode.Parse(await resposta.Content.ReadAsStringAsync())!.AsObject();
        corpo.Remove("instance");
        corpo.Remove("traceId");

        return $"{(int)resposta.StatusCode} {corpo.ToJsonString()}";
    }
}
