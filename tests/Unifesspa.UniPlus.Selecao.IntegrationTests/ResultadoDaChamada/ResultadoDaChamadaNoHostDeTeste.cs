namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ResultadoDaChamada;

using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Monolito.Persistencia;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// O processo com resultado preliminar consolidado no host real, a conta que publica no CGA, que conduz a fase, e a que só publica na
/// unidade dona do processo.
/// </summary>
internal sealed class ResultadoDaChamadaNoHostDeTeste(CascadingFixture fixture, ProcessoSeletivo processo)
{
    internal const string PublicaNoCga = "conta-que-publica-no-cga";
    internal const string PublicaSoNaDona = "conta-que-publica-so-na-dona";
    internal const string NaoEncontrado = "uniplus.selecao.resultado_da_chamada.nao_encontrado";

    internal ProcessoSeletivo Processo => processo;

    internal FaseCronograma Fase => processo.CronogramaFases.Single(static fase => fase.OrganizadaEmChamadas);

    internal ProdutoDaFase Preliminar => Fase.Produtos.Single(static produto => produto.Papel == PapelDaPublicacaoPrevista.Preliminar);

    /// <param name="permissoesNoCga">O que a conta do CGA pode além de publicar.</param>
    internal static Task<ResultadoDaChamadaNoHostDeTeste> CriarAsync(CascadingFixture fixture, params PermissaoSelecao[] permissoesNoCga) =>
        CriarComAssinantesAsync(fixture, AssinantesDoResultadoDeTeste.Lista, permissoesNoCga);

    internal static async Task<ResultadoDaChamadaNoHostDeTeste> CriarComAssinantesAsync(
        CascadingFixture fixture, IReadOnlyList<string> assinantes, params PermissaoSelecao[] permissoesNoCga)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        ProcessoSeletivo publicado = await ProcessoComResultadoConsolidadoDeTeste.PublicarAsync(
            escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>(), $"Resultados por chamada {Guid.CreateVersion7()}", assinantes);
        ResultadoDaChamadaNoHostDeTeste criado = new(fixture, publicado);
        await criado.ConcederAsync(PublicaNoCga, UnidadesDeTeste.Cga.OrigemId, [PermissaoSelecao.DocumentosDaFasePublicar, .. permissoesNoCga]);
        await criado.ConcederAsync(PublicaSoNaDona, publicado.UnidadeAdministradoraOrigemId, PermissaoSelecao.DocumentosDaFasePublicar);
        return criado;
    }

    internal async Task RemoverConcessoesAsync()
    {
        await ConcessoesDeTeste.RemoverDaPessoaAsync(fixture.Factory.Services, PublicaNoCga);
        await ConcessoesDeTeste.RemoverDaPessoaAsync(fixture.Factory.Services, PublicaSoNaDona);
    }

    internal Task ConcederAsync(string conta, Guid unidade, params PermissaoSelecao[] permissoes) =>
        ConcessoesDeTeste.ConcederPermissoesNaUnidadeAsync(
            fixture.Factory.Services, conta, unidade, [.. permissoes.Select(static permissao => permissao.Codigo)]);

    internal Task<T> NoBancoAsync<T>(Func<UniPlusDbContext, Task<T>> acao) =>
        NoBancoComCifraAsync((db, _) => acao(db));

    internal async Task<T> NoBancoComCifraAsync<T>(Func<UniPlusDbContext, ICifradorDoParecer, Task<T>> acao)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        return await acao(
            escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>(), escopo.ServiceProvider.GetRequiredService<ICifradorDoParecer>());
    }

    /// <summary>A conta passa a ter uma inscrição enviada no processo, da pessoa dada ou, sem ela, de Kevin Carvalho.</summary>
    internal async Task<Guid> InscreverAsync(string conta, Cpf? titular = null)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        Guid versao = await escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>().VersoesConfiguracao
            .Where(v => v.ProcessoSeletivoId == processo.Id).Select(static v => v.Id).SingleAsync();
        Guid inscricaoId = Guid.CreateVersion7();
        await escopo.ServiceProvider.GetRequiredService<IInscricaoRepository>().AdicionarAsync(Inscricao.Reidratar(
            inscricaoId, processo.Id,
            TitularDaInscricao.Reidratar(titular ?? PersonasDeTeste.KevinCarvalho, conta, TestAuthHandler.DefaultIssuer),
            EstadoDaInscricao.Reidratar(SituacaoInscricao.Enviada, "000903", CancelamentoDaInscricao.Reidratar(null, null, null)),
            SoComOCpf(versao), 1, new DatasDeGravacaoDaInscricao(default, null)));
        await escopo.ServiceProvider.GetRequiredService<IUnitOfWork>().SalvarAlteracoesAsync();
        return inscricaoId;
    }

    internal async Task<HttpResponseMessage> ObterAsync(string conta, string rota)
    {
        using HttpClient cliente = fixture.Factory.CreateClient();
        return await ObterAsync(cliente, conta, rota);
    }

    internal static async Task<HttpResponseMessage> ObterAsync(HttpClient cliente, string conta, string rota)
    {
        using HttpRequestMessage pedido = new(HttpMethod.Get, new Uri(rota, UriKind.RelativeOrAbsolute));
        pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, conta);
        return await cliente.SendAsync(pedido);
    }

    internal string Rota(Guid chamadaId, Guid? faseId = null, Guid? produtoId = null, Guid? processoId = null) =>
        $"/api/selecao/processos-seletivos/{processoId ?? processo.Id}/fases/{faseId ?? Fase.Id}/chamadas/{chamadaId}"
        + $"/produtos/{produtoId ?? Preliminar.Id}/resultado-preliminar";

    internal WebApplicationFactory<HostAssemblyMarker> HostSemRegistroDeAcesso() => fixture.Factory.WithWebHostBuilder(static builder =>
        builder.ConfigureServices(static servicos =>
            servicos.TrocarServicoDeTeste(ServiceDescriptor.Singleton<IRegistroOperacionalRestrito, RegistroQueFalha>())));

    internal WebApplicationFactory<HostAssemblyMarker> HostComContador(ContadorDeConsultas contador) => fixture.Factory.WithWebHostBuilder(builder =>
        builder.ConfigureServices(servicos => servicos.ConfigureDbContext<MonolitoDbContext>(opcoes => opcoes.AddInterceptors(contador))));

    internal IReadOnlyList<RegistroDecisaoAcesso> RegistrosDeAcesso() =>
        [.. fixture.Factory.Services.GetRequiredService<RegistroDeDecisoesDeTeste>().Registrados.Where(registro => registro.ProcessoId == processo.Id)];

    /// <summary>O que a recusa mostra a quem a recebe.</summary>
    internal static async Task<(string? Codigo, string? Titulo, string? Detalhe)> RecusaAsync(HttpResponseMessage resposta)
    {
        JsonElement corpo = await resposta.Content.ReadFromJsonAsync<JsonElement>();
        return (corpo.GetProperty("code").GetString(), corpo.GetProperty("title").GetString(), corpo.GetProperty("detail").GetString());
    }

    private static FormularioDaInscricao SoComOCpf(Guid versao) => FormularioDaInscricao.Reidratar(
        versao,
        PreenchimentoDoCandidato.Criar(
            OpcoesDeCursoDaInscricao.Reidratar(null, null),
            new Dictionary<string, JsonElement>(StringComparer.Ordinal) { ["CPF"] = JsonSerializer.SerializeToElement(PersonasDeTeste.KevinCarvalho.Valor) },
            new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>>(StringComparer.Ordinal), []),
        new Dictionary<string, JsonElement>(StringComparer.Ordinal),
        new Dictionary<string, DefinicaoDaResposta>(StringComparer.Ordinal)
        {
            ["CPF"] = new(TipoDoValorDeResposta.Texto, Multivalorado: false, Identificador: true),
        },
        FormulariosDoProcessoDeTeste.Produtores(["CPF"], []));

    private sealed class RegistroQueFalha : IRegistroOperacionalRestrito
    {
        public Task RegistrarAsync(IReadOnlyList<RegistroDecisaoAcesso> registros, CancellationToken cancellationToken) =>
            throw new RegistroDeAcessoNaoGravadoException(new InvalidOperationException("tópico fora"));
    }
}
