namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;

using Outbox.Cascading;

using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDaImportacaoDeNotasDeTeste;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ProcessoDoEnemPublicadoDeTeste;

/// <summary>Prepara, pela API e pelo banco reais, o processo em que os testes pedem e consultam o cálculo da classificação.</summary>
internal static class CalculoPelaRotaDeTeste
{
    internal static async Task<Cenario> PrepararComNotasAsync(
        CascadingFixture fixture, string conta, bool desempataPorIdoso = false, PermissaoSelecao? tambem = null)
    {
        Cenario cenario = await PrepararAsync(fixture, conta, PermissaoSelecao.ClassificacaoCalcular, desempataPorIdoso, tambem);
        await ImportarLinhasAsync(fixture, cenario, ArquivoDoInepSintetico.Linha(Pessoas[0], 1), LinhaDaSegundaPessoa());
        return cenario;
    }

    internal static string LinhaDaSegundaPessoa(string notaDeRedacao = "540") =>
        ArquivoDoInepSintetico.Linha(Pessoas[1], 2, ["500", "510", "520", "530", notaDeRedacao]);

    internal static async Task ImportarLinhasAsync(CascadingFixture fixture, Cenario cenario, params string[] linhas)
    {
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpResponseMessage importacao = await ImportarAsync(cliente, cenario, ArquivoDoInepSintetico.Bytes(linhas));
        importacao.StatusCode.Should().Be(HttpStatusCode.Created, await importacao.Content.ReadAsStringAsync());
    }

    /// <summary>Um processo encerrado com duas inscrições de uma opção só, sem notas, e a conta com a permissão na unidade da fase.</summary>
    internal static async Task<Cenario> PrepararAsync(CascadingFixture fixture, string conta,
        PermissaoSelecao? permissao = null, bool desempataPorIdoso = false, PermissaoSelecao? tambem = null)
    {
        Publicado publicado = await SemearEPublicarAsync(fixture, desempataPorIdoso: desempataPorIdoso);
        Dictionary<int, Guid> inscricoes = await ImportacaoDeNotasDeTeste.InscreverAsync(fixture, publicado, [0, 1], semSegundaOpcao: [0, 1]);
        foreach (Guid inscricao in inscricoes.Values) await CompletarAsync(fixture, publicado, inscricao);
        Guid perfil = await ConcessoesDeTeste.CriarPerfilAsync(fixture.Factory.Services,
            [.. new[] { permissao ?? PermissaoSelecao.ClassificacaoCalcular, tambem }.OfType<PermissaoSelecao>().Select(static item => item.Codigo)]);
        await ConcessoesDeTeste.ConcederAsync(fixture.Factory.Services, conta, perfil, EscopoDaConcessao.DaUnidade(UnidadesDeTeste.Cga.OrigemId));
        return new(publicado, inscricoes, fixture);
    }

    // A inscrição semeada pela importação não tem nascimento nem comprovante, e é dele que a classificação lê as modalidades.
    private static async Task CompletarAsync(CascadingFixture fixture, Publicado publicado, Guid inscricao)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        InscricaoRecord gravada = await db.Inscricoes.AsNoTracking().SingleAsync(i => i.Id == inscricao);
        db.RespostasDaInscricao.Add(Nascimento(inscricao, await db.PreenchimentosDoFormulario.Where(p => p.InscricaoId == inscricao).Select(static p => p.Id).SingleAsync()));
        db.ComprovantesInscricao.Add(ComprovanteInscricao.Emitir(inscricao, gravada.NumeroInscricao!, gravada.CreatedAt,
            PreenchimentoDoCandidato.Criar(OpcoesDeCursoDaInscricao.Reidratar(publicado.OfertaTecnologicaId, null), new Dictionary<string, JsonElement>(),
                new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>>(), []),
            new Dictionary<string, JsonElement>(), [], ModalidadesDoEnvio.DoComprovante([new("AC", "Ampla concorrência", 1)], null)));
        await db.SaveChangesAsync();
    }

    private static RespostaDaInscricaoRecord Nascimento(Guid inscricao, Guid preenchimento) => new()
    {
        Id = Guid.CreateVersion7(),
        InscricaoId = inscricao,
        PreenchimentoId = preenchimento,
        DadoCodigo = "DATA_NASCIMENTO",
        Origem = OrigemDaResposta.Informada,
        Tipo = TipoDoValorDeResposta.Data,
        ValorData = new DateOnly(2001, 2, 3),
    };

    internal static string RotaDosCalculos(Cenario cenario) =>
        $"/api/selecao/processos-seletivos/{cenario.Processo.ProcessoId}/produtos-previstos/{HostComCalculoDeTeste.Resultado.Id}/calculos-da-classificacao";

    internal static Task<HttpResponseMessage> PedirAsync(
        WebApplicationFactory<HostAssemblyMarker> host, Cenario cenario, string conta, string? chave = null) =>
        EnviarAsync(host, HttpMethod.Post, RotaDosCalculos(cenario), conta, chave ?? Guid.NewGuid().ToString());

    internal static Task<HttpResponseMessage> ConsultarAsync(WebApplicationFactory<HostAssemblyMarker> host, string rota, string conta) =>
        EnviarAsync(host, HttpMethod.Get, rota, conta, chave: null);

    private static async Task<HttpResponseMessage> EnviarAsync(
        WebApplicationFactory<HostAssemblyMarker> host, HttpMethod metodo, string rota, string conta, string? chave)
    {
        using HttpClient cliente = host.CreateClient();
        using HttpRequestMessage pedido = new(metodo, new Uri(rota, UriKind.RelativeOrAbsolute));
        pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, conta);
        if (chave is not null) pedido.Headers.TryAddWithoutValidation("Idempotency-Key", chave);
        return await cliente.SendAsync(pedido);
    }

    internal static async Task<JsonElement> CorpoAsync(HttpResponseMessage resposta, HttpStatusCode esperado)
    {
        using (resposta)
        {
            string corpo = await resposta.Content.ReadAsStringAsync();
            resposta.StatusCode.Should().Be(esperado, corpo);
            using JsonDocument json = JsonDocument.Parse(corpo);
            return json.RootElement.Clone();
        }
    }

    internal static async Task<T> NoBancoAsync<T>(CascadingFixture fixture, Func<UniPlusDbContext, Task<T>> ler)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        return await ler(escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>());
    }

    internal static Task<string> RenumerarAsync(CascadingFixture fixture, Guid id, string numero) => NoBancoAsync(fixture, async db =>
    {
        string anterior = await db.Inscricoes.Where(inscricao => inscricao.Id == id).Select(static inscricao => inscricao.NumeroInscricao!).SingleAsync();
        await db.Inscricoes.Where(inscricao => inscricao.Id == id).ExecuteUpdateAsync(s => s.SetProperty(static inscricao => inscricao.NumeroInscricao, numero));
        return anterior;
    });

    internal static Task<List<CalculoDaClassificacao>> GravadosAsync(CascadingFixture fixture, Cenario cenario) => NoBancoAsync(fixture, db => db.CalculosDaClassificacao.AsNoTracking()
        .Include(static calculo => calculo.Inscricoes).Where(calculo => calculo.ProcessoSeletivoId == cenario.Processo.ProcessoId)
        .OrderBy(static calculo => calculo.NumeroDoCalculo).ToListAsync());

    internal static Task<int> FaixasEtariasAsync(CascadingFixture fixture, Cenario cenario) => NoBancoAsync(fixture, db => db.RespostasDaInscricao
        .CountAsync(resposta => cenario.Inscricoes.Values.Contains(resposta.InscricaoId) && resposta.DadoCodigo == "FAIXA_ETARIA"));

    internal static Task<Dictionary<Guid, int>> RevisoesAsync(CascadingFixture fixture, Cenario cenario) => NoBancoAsync(fixture, db => db.Inscricoes
        .Where(inscricao => cenario.Inscricoes.Values.Contains(inscricao.Id)).ToDictionaryAsync(static inscricao => inscricao.Id, static inscricao => inscricao.Revisao));

    /// <summary>Avança a revisão noutra transação, já confirmada; se alguém retém a inscrição, falha em vez de esperar.</summary>
    internal static Task<int> AvancarRevisaoSemEsperarAsync(CascadingFixture fixture, Guid id) => NoBancoAsync(fixture, async db =>
    {
        await using IDbContextTransaction transacao = await db.Database.BeginTransactionAsync();
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT set_config('lock_timeout', '300ms', true)");
        int alteradas = await db.Inscricoes.Where(inscricao => inscricao.Id == id)
            .ExecuteUpdateAsync(static s => s.SetProperty(static inscricao => inscricao.Revisao, static inscricao => inscricao.Revisao + 1));
        await transacao.CommitAsync();
        return alteradas;
    });
}
