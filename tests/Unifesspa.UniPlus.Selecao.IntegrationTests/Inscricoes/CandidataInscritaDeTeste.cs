namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.Monolito.Persistencia;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static CenarioDeInscricaoPublicada;
using static PublicacaoDoProcessoDeTeste;

/// <summary>
/// A candidata de teste com a inscrição enviada num processo com habilitação, atendida pelo host com o relógio que o
/// cenário move: a inscrição se faz no período dela, e as convocações se leem no prazo da chamada.
/// </summary>
internal sealed class CandidataInscritaDeTeste : IAsyncDisposable
{
    private static readonly DateTimeOffset NaInscricao = new(2026, 1, 15, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset NaHabilitacao = new(2026, 2, 5, 12, 0, 0, TimeSpan.Zero);

    private readonly CascadingFixture _fixture;
    private readonly RelogioControlado _relogio;
    private readonly WebApplicationFactory<HostAssemblyMarker> _host;
    private readonly HttpClient _cliente;
    private readonly HostDaCandidataDeTeste? _hostProprio;
    private readonly List<WebApplicationFactory<HostAssemblyMarker>> _servidoresDerivados = [];

    private CandidataInscritaDeTeste(
        CascadingFixture fixture, ProcessoSeletivo processo, HostDaCandidataDeTeste? host, IConsultaDoVinculoAtivo? vinculo)
    {
        _fixture = fixture;
        Processo = processo;
        _hostProprio = host is null || vinculo is not null ? new HostDaCandidataDeTeste(fixture, vinculo) : null;
        HostDaCandidataDeTeste usado = _hostProprio ?? host!;
        _relogio = usado.Relogio;
        _relogio.ParaNo(NaInscricao);
        _host = usado.Host;
        _cliente = _host.CreateClient();
    }

    public ProcessoSeletivo Processo { get; }

    public Guid InscricaoId { get; private set; }

    /// <summary>O host da candidata, para quem mais age no processo com o mesmo relógio.</summary>
    public WebApplicationFactory<HostAssemblyMarker> Host => _host;

    private string Rota => $"/api/selecao/processos-seletivos/{Processo.Id}/inscricao";

    public static Task<CandidataInscritaDeTeste> CriarAsync(CascadingFixture fixture, string nomeDoProcesso) =>
        CriarAsync(fixture, ProcessoComHabilitacaoDeTeste.Montar(nomeDoProcesso));

    /// <param name="respostas">As respostas às perguntas que o processo acrescenta ao formulário de inscrição.</param>
    /// <param name="dadosCalculados">Os dados calculados que a publicação congela, quando o processo cita um além dos da família.</param>
    /// <param name="host">O host que a classe de testes mantém para todas as candidatas; sem ele, a candidata tem o próprio.</param>
    /// <param name="vinculo">Quem responde pelo sistema acadêmico, e então a candidata tem o próprio host; sem ele, a consulta desligada.</param>
    public static async Task<CandidataInscritaDeTeste> CriarAsync(
        CascadingFixture fixture, ProcessoSeletivo processo, IReadOnlyDictionary<string, JsonElement>? respostas = null,
        IReadOnlyDictionary<string, DadoDerivadoCongelado>? dadosCalculados = null, HostDaCandidataDeTeste? host = null,
        IConsultaDoVinculoAtivo? vinculo = null)
    {
        await using (AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope())
        {
            await PublicarEDivulgarAsync(escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>(), processo,
                relogio: DentroDoPeriodo, catalogo: ProcessoComHabilitacaoDeTeste.CatalogoComAModalidadeDaConvocacao,
                dadosCalculados: dadosCalculados ?? ProcessoComFamiliaNaHabilitacaoDeTeste.DadosCalculadosComAMaioridade);
        }

        CandidataInscritaDeTeste candidata = new(fixture, processo, host, vinculo);
        candidata.InscricaoId = await candidata.EnviarInscricaoAsync(candidata._cliente, respostas ?? new Dictionary<string, JsonElement>());
        candidata._relogio.ParaNo(NaHabilitacao);
        return candidata;
    }

    /// <summary>Inscreve no mesmo processo outra pessoa, com conta e CPF próprios; o cliente devolvido fala em nome dela.</summary>
    public async Task<HttpClient> InscreverOutraPessoaAsync(WebApplicationFactory<HostAssemblyMarker> host)
    {
        ArgumentNullException.ThrowIfNull(host);
        _relogio.ParaNo(NaInscricao);
        HttpClient outra = host.CreateDefaultClient(new EmNomeDeOutraPessoa());
        await EnviarInscricaoAsync(outra, new Dictionary<string, JsonElement>
        {
            ["NOME"] = JsonSerializer.SerializeToElement(PersonasDeTeste.NomeKevinCarvalho),
            ["CPF"] = JsonSerializer.SerializeToElement(PersonasDeTeste.KevinCarvalho.Valor),
        });
        _relogio.ParaNo(NaHabilitacao);
        return outra;
    }

    public async Task<IReadOnlyList<Guid>> ConvocarAsync(string modalidade, params Guid[] inscricoes)
    {
        await using AsyncServiceScope escopo = _fixture.Factory.Services.CreateAsyncScope();
        return await ProcessoComHabilitacaoDeTeste.ConvocarAsync(
            escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>(), Processo, modalidade, inscricoes);
    }

    /// <summary>Convoca a candidata de novo na mesma fase, pela segunda chamada, como quem muda de modalidade.</summary>
    public async Task<Guid> ConvocarNaSegundaChamadaAsync(string modalidade)
    {
        await using AsyncServiceScope escopo = _fixture.Factory.Services.CreateAsyncScope();
        IReadOnlyList<Guid> convocacoes = await ProcessoComHabilitacaoDeTeste.ConvocarAsync(
            escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>(), Processo, modalidade, [InscricaoId], numero: 2);
        return convocacoes[0];
    }

    /// <summary>
    /// Grava o processo retificado como a versão que sucede a da inscrição e convoca a candidata nela, na segunda chamada,
    /// pela oferta dada.
    /// </summary>
    public async Task<Guid> ConvocarNaRetificacaoAsync(ProcessoSeletivo retificado, Guid ofertaCursoId)
    {
        await using AsyncServiceScope escopo = _fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        VersaoConfiguracao versao = await GravarRetificacaoVigenteAPartirDeAsync(db, Processo.Id, retificado, DadosDoEdital(),
            NaHabilitacao, ProcessoComFamiliaNaHabilitacaoDeTeste.DadosCalculadosComAMaioridade);
        IReadOnlyList<Guid> convocacoes = await ProcessoComHabilitacaoDeTeste.GravarChamadaAsync(db,
            ProcessoComHabilitacaoDeTeste.NovaChamada(Processo.Id, versao.Id, ProcessoComHabilitacaoDeTeste.FaseDaChamada, numero: 2),
            () => ProcessoComHabilitacaoDeTeste.Grupo(ofertaCursoId, "LB_EP"), [InscricaoId]);
        return convocacoes[0];
    }

    public async Task<Guid> ConvocarNaPreHabilitacaoAsync(string modalidade)
    {
        await using AsyncServiceScope escopo = _fixture.Factory.Services.CreateAsyncScope();
        IReadOnlyList<Guid> convocacoes = await ProcessoComHabilitacaoDeTeste.ConvocarAsync(
            escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>(), Processo, modalidade, [InscricaoId],
            ProcessoComHabilitacaoDeTeste.FaseDaPreHabilitacao);
        return convocacoes[0];
    }

    public async Task GuardarNaPreHabilitacaoAsync(Guid convocacaoId)
    {
        await using AsyncServiceScope escopo = _fixture.Factory.Services.CreateAsyncScope();
        await ProcessoComHabilitacaoDeTeste.GuardarNaPreHabilitacaoAsync(
            escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>(), InscricaoId, convocacaoId);
    }

    /// <summary>Pede a verificação do vínculo ativo de graduação para a convocação.</summary>
    public Task<HttpResponseMessage> VerificarVinculoAsync(Guid convocacaoId, HttpClient? cliente = null) => InscricaoPelaBordaDeTeste.EnviarAsync(
        cliente ?? _cliente, HttpMethod.Post, $"{Rota}/convocacoes/{convocacaoId}/consulta-de-vinculo", "consulta-de-vinculo", null, null, null);

    public async Task<HttpResponseMessage> VerificarVinculoDosConvocadosAsync(Guid faseId, Guid chamadaId, string conta, HttpClient? cliente = null)
    {
        string rota = $"/api/selecao/processos-seletivos/{Processo.Id}/fases/{faseId}/chamadas/{chamadaId}/convocacoes/consulta-de-vinculo";
        using HttpRequestMessage pedido = new(HttpMethod.Post, new Uri(rota, UriKind.Relative));
        pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, conta);
        pedido.Headers.TryAddWithoutValidation("Accept", "application/vnd.uniplus.consulta-de-vinculo-dos-convocados.v1+json");
        return await (cliente ?? _cliente).SendAsync(pedido);
    }

    public Task<HttpResponseMessage> ListarAsync() => InscricaoPelaBordaDeTeste.EnviarAsync(
        _cliente, HttpMethod.Get, $"{Rota}/convocacoes", "convocacoes-da-inscricao", null, null, null);

    public Task<HttpResponseMessage> PedidosDeReenvioAsync(Guid convocacaoId, HttpClient? cliente = null) => InscricaoPelaBordaDeTeste.EnviarAsync(
        cliente ?? _cliente, HttpMethod.Get, $"{Rota}/convocacoes/{convocacaoId}/pedidos-de-reenvio", "pedidos-de-reenvio-da-convocacao", null, null, null);

    public Task<HttpResponseMessage> AbrirAsync(Guid convocacaoId, string formulario, HttpClient? cliente = null) => InscricaoPelaBordaDeTeste.EnviarAsync(
        cliente ?? _cliente, HttpMethod.Get, $"{Rota}/convocacoes/{convocacaoId}/formularios/{formulario}", "formulario-da-convocacao", null, null, null);

    public Task<HttpResponseMessage> AvaliarAsync(Guid convocacaoId, string formulario, object naTela) => InscricaoPelaBordaDeTeste.EnviarAsync(
        _cliente, HttpMethod.Post, $"{Rota}/convocacoes/{convocacaoId}/formularios/{formulario}/avaliacoes", "avaliacao-da-convocacao", naTela, null, null);

    /// <summary>Guarda o rascunho do formulário; sem ETag, o pedido vai sem a precondição.</summary>
    public Task<HttpResponseMessage> SalvarAsync(Guid convocacaoId, string formulario, object rascunho, string? etag) => InscricaoPelaBordaDeTeste.EnviarAsync(
        _cliente, HttpMethod.Put, $"{Rota}/convocacoes/{convocacaoId}/formularios/{formulario}", "formulario-da-convocacao", rascunho, etag, null);

    /// <summary>Envia o formulário da convocação; sem ETag, o pedido vai sem a precondição, e sem cliente, usa o do host da candidata.</summary>
    public Task<HttpResponseMessage> EnviarFormularioAsync(
        Guid convocacaoId, string formulario, object corpo, string? etag, string? chave = null, HttpClient? cliente = null) =>
        InscricaoPelaBordaDeTeste.EnviarAsync(cliente ?? _cliente, HttpMethod.Post, RotaDoEnvio(convocacaoId, formulario), "recibo-da-convocacao", corpo, etag, chave);

    public async Task<HttpResponseMessage> EnviarFormularioSemChaveAsync(Guid convocacaoId, string formulario, string etag)
    {
        using HttpRequestMessage pedido = new(HttpMethod.Post, new Uri(RotaDoEnvio(convocacaoId, formulario), UriKind.Relative));
        InscricaoPelaBordaDeTeste.PrepararRequest(pedido, "recibo-da-convocacao");
        pedido.Content = JsonContent.Create(new { });
        pedido.Headers.TryAddWithoutValidation("If-Match", etag);
        return await _cliente.SendAsync(pedido);
    }

    public Task<HttpResponseMessage> ComprovanteAsync(Guid convocacaoId, string formulario, int numero) => InscricaoPelaBordaDeTeste.EnviarAsync(
        _cliente, HttpMethod.Get, $"{Rota}/convocacoes/{convocacaoId}/formularios/{formulario}/comprovantes/{numero}",
        "comprovante-da-convocacao", null, null, null);

    public Task<HttpResponseMessage> DescartarCorrecaoAsync(Guid convocacaoId, string formulario) =>
        PedirSobreArquivoAsync(HttpMethod.Delete, $"/convocacoes/{convocacaoId}/formularios/{formulario}/correcao-pendente", null);

    public Task<HttpResponseMessage> PedirCodigoDoEmailAsync(
        Guid convocacaoId, string formulario, string endereco, HttpClient? cliente = null) => InscricaoPelaBordaDeTeste.EnviarAsync(
        cliente ?? _cliente, HttpMethod.Post, $"{Rota}/convocacoes/{convocacaoId}/formularios/{formulario}/confirmacao-do-email/codigo",
        "confirmacao-do-email", new { endereco }, null, null);

    public Task<HttpResponseMessage> ConfirmarEmailAsync(Guid convocacaoId, string formulario, string codigo, HttpClient? cliente = null) =>
        InscricaoPelaBordaDeTeste.EnviarAsync(
            cliente ?? _cliente, HttpMethod.Post, $"{Rota}/convocacoes/{convocacaoId}/formularios/{formulario}/confirmacao-do-email",
            "confirmacao-do-email", new { codigo }, null, null);

    /// <summary>O mesmo host, com os serviços que o teste troca.</summary>
    public WebApplicationFactory<HostAssemblyMarker> HostComServicos(Action<IServiceCollection> trocar) =>
        Derivar(builder => builder.ConfigureTestServices(trocar));

    private string RotaDoEnvio(Guid convocacaoId, string formulario) => $"{Rota}/convocacoes/{convocacaoId}/formularios/{formulario}/envio";

    /// <summary>Inicia o envio de um documento do formulário da chamada; sem cliente, usa o do host da candidata.</summary>
    public Task<HttpResponseMessage> IniciarEnvioAsync(Guid convocacaoId, string formulario, object corpo, HttpClient? cliente = null) =>
        PedirSobreArquivoAsync(HttpMethod.Post, $"/convocacoes/{convocacaoId}/formularios/{formulario}/documentos/envios", corpo, cliente);

    public Task<HttpResponseMessage> ConfirmarEnvioAsync(Guid convocacaoId, string formulario, Guid arquivoId, string etag) => PedirSobreArquivoAsync(
        HttpMethod.Post, $"/convocacoes/{convocacaoId}/formularios/{formulario}/documentos/envios/{arquivoId}/confirmacao", new { etag });

    public Task<HttpResponseMessage> RemoverArquivoAsync(Guid convocacaoId, string formulario, Guid arquivoId) => PedirSobreArquivoAsync(
        HttpMethod.Delete, $"/convocacoes/{convocacaoId}/formularios/{formulario}/documentos/arquivos/{arquivoId}", null);

    /// <summary>A confirmação pela rota dos documentos da inscrição.</summary>
    public Task<HttpResponseMessage> ConfirmarNaInscricaoAsync(Guid arquivoId, string etag) =>
        PedirSobreArquivoAsync(HttpMethod.Post, $"/documentos/envios/{arquivoId}/confirmacao", new { etag });

    /// <summary>A remoção pela rota dos documentos da inscrição.</summary>
    public Task<HttpResponseMessage> RemoverNaInscricaoAsync(Guid arquivoId) =>
        PedirSobreArquivoAsync(HttpMethod.Delete, $"/documentos/arquivos/{arquivoId}", null);

    /// <summary>A abertura de um arquivo dela, da inscrição ou de uma convocação.</summary>
    public Task<HttpResponseMessage> AbrirArquivoAsync(Guid arquivoId) =>
        PedirSobreArquivoAsync(HttpMethod.Get, $"/documentos/arquivos/{arquivoId}/acesso", null);

    // As rotas de arquivo não negociam a versão do recurso pelo Accept.
    private async Task<HttpResponseMessage> PedirSobreArquivoAsync(HttpMethod metodo, string caminho, object? corpo, HttpClient? cliente = null)
    {
        using HttpRequestMessage pedido = new(metodo, new Uri($"{Rota}{caminho}", UriKind.Relative));
        InscricaoPelaBordaDeTeste.PrepararRequest(pedido, "arquivo-do-candidato");
        pedido.Headers.Accept.Clear();
        InscricaoPelaBordaDeTeste.AdicionarCorpoEPrecondicoes(pedido, corpo, null, metodo, null);
        return await (cliente ?? _cliente).SendAsync(pedido);
    }

    /// <summary>Os serviços do host, com o relógio da candidata.</summary>
    public IServiceProvider Servicos => _host.Services;

    public WebApplicationFactory<HostAssemblyMarker> HostComTransacoesDoPedido(string rota) => TransacoesDoPedido.Instalar(_host, rota);

    /// <summary>O mesmo host, com um interceptador que segura um comando ou uma confirmação do banco.</summary>
    public WebApplicationFactory<HostAssemblyMarker> HostComPausa(IInterceptor pausa) => HostComInterceptador(pausa);

    /// <summary>O mesmo host, com um interceptador das operações do banco.</summary>
    public WebApplicationFactory<HostAssemblyMarker> HostComInterceptador(IInterceptor interceptador) =>
        Derivar(builder => builder.ConfigureTestServices(servicos =>
            servicos.ConfigureDbContext<MonolitoDbContext>(opcoes => opcoes.AddInterceptors(interceptador))));

    // O .NET desliga servidores derivados do host principal ao desligá-lo, mas não os derivados deste; por isso os guardamos.
    private WebApplicationFactory<HostAssemblyMarker> Derivar(Action<IWebHostBuilder> configurar)
    {
        WebApplicationFactory<HostAssemblyMarker> derivado = _host.WithWebHostBuilder(configurar);
        _servidoresDerivados.Add(derivado);
        return derivado;
    }

    public async Task<T> ConsultarAsync<T>(Func<UniPlusDbContext, Task<T>> consulta)
    {
        await using AsyncServiceScope escopo = _fixture.Factory.Services.CreateAsyncScope();
        return await consulta(escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>());
    }

    /// <summary>Leva o relógio do host ao instante dado.</summary>
    public void IrPara(DateTimeOffset instante) => _relogio.ParaNo(instante);

    /// <summary>Cancela a inscrição dentro do período dela e devolve o relógio ao prazo da chamada.</summary>
    public async Task CancelarAsync()
    {
        _relogio.ParaNo(NaInscricao);
        JsonElement inscricao = await InscricaoPelaBordaDeTeste.LerAsync(_cliente, Processo.Id);
        using HttpResponseMessage cancelada = await InscricaoPelaBordaDeTeste.EnviarAsync(
            _cliente, HttpMethod.Post, $"{Rota}/cancelamento", "inscricao", new { }, inscricao.GetProperty("eTag").GetString(), null);
        cancelada.StatusCode.Should().Be(HttpStatusCode.NoContent, await cancelada.Content.ReadAsStringAsync());
        _relogio.ParaNo(NaHabilitacao);
    }

    /// <summary>Quanto há gravado da inscrição: preenchimentos, respostas, pessoas de grupo e aceites.</summary>
    public async Task<(int Preenchimentos, int Respostas, int Pessoas, int Aceites)> ContarGravadosAsync()
    {
        await using AsyncServiceScope escopo = _fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        return (
            await db.PreenchimentosDoFormulario.CountAsync(p => p.InscricaoId == InscricaoId),
            await db.RespostasDaInscricao.CountAsync(r => r.InscricaoId == InscricaoId),
            await db.OcorrenciasDeGrupoDaInscricao.CountAsync(o => o.InscricaoId == InscricaoId),
            await db.AceitesDaInscricao.CountAsync(a => a.InscricaoId == InscricaoId));
    }

    public async ValueTask DisposeAsync()
    {
        _cliente.Dispose();
        foreach (WebApplicationFactory<HostAssemblyMarker> derivado in _servidoresDerivados) await derivado.DisposeAsync();
        if (_hostProprio is not null) await _hostProprio.DisposeAsync();
    }

    private async Task<Guid> EnviarInscricaoAsync(HttpClient cliente, IReadOnlyDictionary<string, JsonElement> respostas)
    {
        JsonElement rascunho = await InscricaoPelaBordaDeTeste.IniciarAsync(cliente, Processo.Id);
        using HttpResponseMessage enviada = await InscricaoPelaBordaDeTeste.EnviarAsync(
            cliente, HttpMethod.Post, $"{Rota}/envio", "recibo-da-inscricao",
            Pedido(respostas), rascunho.GetProperty("eTag").GetString(), null);
        enviada.IsSuccessStatusCode.Should().BeTrue(await enviada.Content.ReadAsStringAsync());
        return rascunho.GetProperty("id").GetGuid();
    }

    // O processo cuja inscrição não pergunta a composição familiar não a recebe no pedido.
    private InscricaoRequest Pedido(IReadOnlyDictionary<string, JsonElement> respostas)
    {
        InscricaoRequest completo = PedidoDeEnvio(Processo, respostas);
        return Processo.GruposColetados.Any(static g => g.Codigo == "COMPOSICAO_FAMILIAR") ? completo : completo with { Grupos = null };
    }
    // Os pedidos de teste saem com a conta da dona; este troca quem assina antes de o pedido chegar ao host.
    private sealed class EmNomeDeOutraPessoa : DelegatingHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Trocar(request, TestAuthHandler.UserIdHeader, "sub-outra-pessoa-convocacao");
            Trocar(request, TestAuthHandler.CpfHeader, PersonasDeTeste.KevinCarvalho.Valor);
            Trocar(request, TestAuthHandler.NameHeader, PersonasDeTeste.NomeKevinCarvalho);
            return base.SendAsync(request, cancellationToken);
        }

        private static void Trocar(HttpRequestMessage request, string cabecalho, string valor)
        {
            request.Headers.Remove(cabecalho);
            request.Headers.TryAddWithoutValidation(cabecalho, valor);
        }
    }
}
