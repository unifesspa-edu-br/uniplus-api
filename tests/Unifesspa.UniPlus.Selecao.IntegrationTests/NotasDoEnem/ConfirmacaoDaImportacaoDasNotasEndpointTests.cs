namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using System.Collections.Concurrent;
using System.Net;
using System.Security.Claims;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Npgsql;

using Outbox.Cascading;

using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

using Wolverine;
using Wolverine.Runtime;
using Wolverine.Transports;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDaImportacaoDeNotasDeTeste;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDoCalculoPelaRota;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ProcessoDoEnemPublicadoDeTeste;

/// <summary>
/// A confirmação do fim da importação das notas pela rota, com o Postgres e a autorização reais. Quem confirma é a conta que preside a
/// banca de importação no processo semeado; quem pede o cálculo é a unidade responsável.
/// </summary>
[Trait("Category", "Integration")]
[Collection(ConsumidorDoCalculoColecao.Nome)]
public sealed partial class ConfirmacaoDaImportacaoDasNotasEndpointTests(CascadingFixture fixture) : IAsyncLifetime
{
    private const string NaoConfirmada = "uniplus.selecao.notas_do_enem.importacao_das_notas_nao_confirmada";
    private static readonly Uri FilaDoCalculo = new("postgresql://selecao_calculo_da_classificacao/");
    private readonly WebApplicationFactory<HostAssemblyMarker> _host = HostComCalculoDeTeste.Criar(fixture, umaOpcao: true);
    private readonly ApoioDoCalculoPelaRota _apoio = new(fixture);

    public async Task InitializeAsync()
    {
        await ConcessoesDeTeste.RemoverDaPessoaAsync(fixture.Factory.Services, Marlene);
        // O host da fixture lê a configuração sem a fase do resultado: com o consumidor dele parado, quem consome é o host do teste.
        // Sem prazo: a pausa com prazo agenda a volta, que chegaria no meio de um teste seguinte.
        await ConsumidorDe(fixture.Factory).StopAndDrainAsync();
    }

    public async Task DisposeAsync()
    {
        await _host.DisposeAsync();
        await ConsumidorDe(fixture.Factory).StartAsync();
    }

    [Fact(DisplayName = "A confirmação inicia o cálculo em nome de quem confirmou; repetida, devolve a mesma sem gravar outra")]
    public async Task Confirmar_GravaUmaVez()
    {
        Cenario cenario = await _apoio.PrepararComNotasImportadasAsync();
        (await CorpoAsync(await PedirAsync(_host, cenario), HttpStatusCode.UnprocessableEntity)).GetRawText().Should().Contain(NaoConfirmada);

        JsonElement criada = await CorpoAsync(await ConfirmarAsync(cenario), HttpStatusCode.Created);
        await AguardarCalculoAsync(cenario);
        JsonElement repetida = await CorpoAsync(await ConfirmarAsync(cenario), HttpStatusCode.OK);

        repetida.GetRawText().Should().Be(criada.GetRawText());
        ConfirmacaoDaImportacaoDasNotas gravada = (await GravadasAsync(cenario)).Should().ContainSingle().Which;
        gravada.Id.Should().Be(criada.GetProperty("id").GetGuid());
        gravada.ResumoDasEntradas.Should().NotBeNull();
        (await CalculosAsync(cenario)).Should().ContainSingle().Which.CalculadoPorConta.Should().Be("test-user-id");
        // As entradas são as mesmas: o pedido da unidade devolve o cálculo que a confirmação iniciou.
        await CorpoAsync(await PedirAsync(_host, cenario), HttpStatusCode.OK);
    }

    [Fact(DisplayName = "O cálculo que falha é tentado de novo e vai para a fila de erros, sem desfazer a confirmação")]
    public async Task Confirmar_CalculoFalha_MantemAConfirmacao()
    {
        ConcurrentQueue<Guid> tentativas = [];
        await using WebApplicationFactory<HostAssemblyMarker> hostQueFalha = HostComCalculoDeTeste.Criar(fixture, umaOpcao: true, antesDeGravar: processo =>
        {
            tentativas.Enqueue(processo);
            throw new InvalidOperationException("Falha de teste no cálculo.");
        });
        Cenario cenario = await _apoio.PrepararComNotasImportadasAsync();

        await CorpoAsync(await EnviarAsync(Requisicao(HttpMethod.Post, Rota(cenario)), chave: null, hostQueFalha), HttpStatusCode.Created);
        await AguardarNaFilaDeErrosAsync(cenario.Processo.ProcessoId);

        tentativas.Should().Equal(Enumerable.Repeat(cenario.Processo.ProcessoId, 4));
        (await GravadasAsync(cenario)).Should().ContainSingle();
        (await CalculosAsync(cenario)).Should().BeEmpty();
    }

    [Fact(DisplayName = "A mesma chave de repetição devolve a resposta do primeiro pedido")]
    public async Task Confirmar_MesmaChave_MesmaResposta()
    {
        Cenario cenario = await _apoio.PrepararComNotasImportadasAsync();
        string chave = Guid.NewGuid().ToString();
        JsonElement primeira = await CorpoAsync(await ConfirmarAsync(cenario, chave), HttpStatusCode.Created);

        JsonElement repetida = await CorpoAsync(await ConfirmarAsync(cenario, chave), HttpStatusCode.Created);

        repetida.GetRawText().Should().Be(primeira.GetRawText());
        (await GravadasAsync(cenario)).Should().ContainSingle();
        await AguardarCalculoAsync(cenario);
    }

    [Fact(DisplayName = "Sem a consulta ao INEP respondida, a confirmação é recusada e nada é gravado")]
    public async Task Confirmar_ConsultaIncompleta_Recusa()
    {
        Cenario cenario = await _apoio.PrepararAsync();

        string recusa = (await CorpoAsync(await ConfirmarAsync(cenario), HttpStatusCode.UnprocessableEntity)).GetRawText();

        recusa.Should().Contain("uniplus.selecao.notas_do_enem.consulta_do_inep_incompleta").And.NotContain(NaoConfirmada).And.NotContain("UNI-");
        (await GravadasAsync(cenario)).Should().BeEmpty();
    }

    [Fact(DisplayName = "Com as inscrições em andamento, a confirmação é recusada")]
    public async Task Confirmar_InscricoesAbertas_Recusa()
    {
        Publicado publicado = await SemearEPublicarAsync(fixture, DateTimeOffset.UtcNow.AddDays(5));
        Cenario cenario = new(publicado, new Dictionary<int, Guid>(), fixture);

        string recusa = (await CorpoAsync(await ConfirmarAsync(cenario), HttpStatusCode.UnprocessableEntity)).GetRawText();

        recusa.Should().Contain("uniplus.selecao.notas_do_enem.inscricoes_em_andamento");
        (await GravadasAsync(cenario)).Should().BeEmpty();
    }

    [Fact(DisplayName = "A retificação que não reabre as inscrições mantém a confirmação")]
    public async Task Confirmar_RetificacaoSemReabrir_Mantem()
    {
        Cenario cenario = await _apoio.PrepararComNotasImportadasAsync();
        JsonElement criada = await CorpoAsync(await ConfirmarAsync(cenario), HttpStatusCode.Created);
        await AguardarCalculoAsync(cenario);
        await RetificarAsync(cenario, inscricoesAte: null);

        JsonElement mantida = await CorpoAsync(await ConfirmarAsync(cenario), HttpStatusCode.OK);

        mantida.GetProperty("id").GetGuid().Should().Be(criada.GetProperty("id").GetGuid());
        await CorpoAsync(await PedirAsync(_host, cenario), HttpStatusCode.Created);
    }

    [Fact(DisplayName = "A retificação que reabre as inscrições invalida a confirmação, e confirmar de novo grava outra")]
    public async Task Confirmar_RetificacaoReabre_Invalida()
    {
        Cenario cenario = await _apoio.PrepararComNotasImportadasAsync();
        JsonElement criada = await CorpoAsync(await ConfirmarAsync(cenario), HttpStatusCode.Created);
        await AguardarCalculoAsync(cenario);
        await ReabrirAsInscricoesEAguardarOFimAsync(cenario);

        string recusa = (await CorpoAsync(await PedirAsync(_host, cenario), HttpStatusCode.UnprocessableEntity)).GetRawText();
        await _apoio.ConsultarOInepDeNovoAsync(cenario);
        JsonElement outra = await CorpoAsync(await ConfirmarAsync(cenario), HttpStatusCode.Created);

        recusa.Should().Contain(NaoConfirmada);
        outra.GetProperty("id").GetGuid().Should().NotBe(criada.GetProperty("id").GetGuid());
        (await GravadasAsync(cenario)).Should().HaveCount(2);
        await AguardarCalculoAsync(cenario, quantos: 2);
    }

    [Fact(DisplayName = "Quem tem inscrição no processo recebe 403 antes de qualquer conferência")]
    public async Task Confirmar_Inscrito_Impedido()
    {
        Cenario cenario = await _apoio.PrepararAsync();
        await _apoio.NoBancoAsync(db => db.Inscricoes.Where(i => i.Id == cenario.Inscricoes[0]).ExecuteUpdateAsync(static s => s
            .SetProperty(static i => i.ContaId, "test-user-id").SetProperty(static i => i.EmissorToken, TestAuthHandler.DefaultIssuer)));

        using HttpResponseMessage resposta = await ConfirmarAsync(cenario);

        resposta.StatusCode.Should().Be(HttpStatusCode.Forbidden, await resposta.Content.ReadAsStringAsync());
        (await GravadasAsync(cenario)).Should().BeEmpty();
    }

    [Fact(DisplayName = "Permissão sem designação à banca e designação sem permissão recebem 404, e sem login é 401")]
    public async Task Confirmar_SemAcesso_NaoEncontrado()
    {
        Publicado publicado = await SemearEPublicarSemDesignacaoAsync(fixture);
        Cenario cenario = new(publicado, new Dictionary<int, Guid>(), fixture);
        string semDesignacao = await ContaComPermissaoAsync();
        string semPermissao = $"banca.confirmacao.{Guid.NewGuid():N}";
        await DesignarAsync(fixture, publicado.ProcessoId, new(TestAuthHandler.DefaultIssuer, semPermissao), FuncaoNaBanca.Presidencia);

        using HttpResponseMessage primeira = await PedirComoAsync(cenario, semDesignacao);
        using HttpResponseMessage segunda = await PedirComoAsync(cenario, semPermissao);
        using HttpResponseMessage semLogin = await EnviarAsync(Requisicao(HttpMethod.Post, Rota(cenario), papel: null), chave: null);

        primeira.StatusCode.Should().Be(HttpStatusCode.NotFound);
        segunda.StatusCode.Should().Be(HttpStatusCode.NotFound);
        semLogin.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await GravadasAsync(cenario)).Should().BeEmpty();
    }

    [Fact(DisplayName = "A etapa que não é a da nota do ENEM não recebe confirmação: a resposta é a mesma do processo que não existe")]
    public async Task Confirmar_OutraEtapa_NaoEncontrada()
    {
        Publicado publicado = await SemearEPublicarAsync(fixture);
        Cenario cenario = new(publicado, new Dictionary<int, Guid>(), fixture);

        using HttpResponseMessage resposta = await EnviarAsync(Requisicao(HttpMethod.Post, Rota(cenario, Guid.CreateVersion7())), chave: null);

        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await GravadasAsync(cenario)).Should().BeEmpty();
    }

    [Theory(DisplayName = "Se a presidência ou a configuração muda depois de o acesso ser decidido, a confirmação é recusada sem gravar")]
    [InlineData(true, AtoDaBancaErrorCodes.DesignacaoMudou)]
    [InlineData(false, AtoDaBancaErrorCodes.ConfiguracaoMudou)]
    public async Task Confirmar_MudouDepoisDaAutorizacao_Recusa(bool revogaAPresidencia, string codigo)
    {
        Publicado publicado = await SemearEPublicarSemDesignacaoAsync(fixture);
        Cenario cenario = new(publicado, new Dictionary<int, Guid>(), fixture);
        string conta = await ContaComPermissaoAsync();
        DesignacaoNaBanca presidencia = await DesignarAsync(fixture, publicado.ProcessoId, new(TestAuthHandler.DefaultIssuer, conta), FuncaoNaBanca.Presidencia);
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        DefinirIdentidade(escopo.ServiceProvider, conta);
        AtoAutorizadoDaBanca ato = await AtoDaBancaAsync(escopo.ServiceProvider, publicado.ProcessoId);
        await (revogaAPresidencia ? RevogarAsync(presidencia) : RetificarAsync(cenario, inscricoesAte: null));

        Result<RegistroDaImportacaoConfirmada> resultado = await escopo.ServiceProvider.GetRequiredService<IMessageBus>()
            .InvokeAsync<Result<RegistroDaImportacaoConfirmada>>(new ConfirmarImportacaoDasNotasCommand(publicado.ProcessoId, publicado.EtapaDoEnemId, ato));

        resultado.Error!.Code.Should().Be(codigo);
        (await GravadasAsync(cenario)).Should().BeEmpty();
    }

    private static void DefinirIdentidade(IServiceProvider servicos, string conta)
    {
        DefaultHttpContext http = new() { RequestServices = servicos };
        http.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", conta),
            new Claim("iss", TestAuthHandler.DefaultIssuer), new Claim("jti", Guid.NewGuid().ToString())], "Test"));
        servicos.GetRequiredService<IHttpContextAccessor>().HttpContext = http;
    }

    private async Task RevogarAsync(DesignacaoNaBanca designacao)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        DesignacaoNaBanca viva = await db.Set<DesignacaoNaBanca>().SingleAsync(d => d.Id == designacao.Id);
        viva.Revogar(new PessoaDaBanca(TestAuthHandler.DefaultIssuer, "autora-da-portaria"), DateTimeOffset.UtcNow).IsSuccess.Should().BeTrue();
        await db.SaveChangesAsync();
    }

    private Task<HttpResponseMessage> ConfirmarAsync(Cenario cenario, string? chave = null) =>
        EnviarAsync(Requisicao(HttpMethod.Post, Rota(cenario)), chave);

    private Task<HttpResponseMessage> PedirComoAsync(Cenario cenario, string conta)
    {
        HttpRequestMessage pedido = Requisicao(HttpMethod.Post, Rota(cenario));
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, conta);
        return EnviarAsync(pedido, chave: null);
    }

    private async Task<HttpResponseMessage> EnviarAsync(
        HttpRequestMessage pedido, string? chave, WebApplicationFactory<HostAssemblyMarker>? host = null)
    {
        using (pedido)
        {
            pedido.Headers.TryAddWithoutValidation("Idempotency-Key", chave ?? Guid.NewGuid().ToString());
            using HttpClient cliente = (host ?? _host).CreateClient();
            return await cliente.SendAsync(pedido);
        }
    }

    private async Task<string> ContaComPermissaoAsync(PermissaoSelecao? permissao = null)
    {
        string conta = $"banca.confirmacao.{Guid.NewGuid():N}";
        await ConcederAsync(conta, permissao ?? PermissaoSelecao.NotasEnemImportar, UnidadesDeTeste.Ceps.OrigemId);
        return conta;
    }

    private async Task ConcederAsync(string conta, PermissaoSelecao permissao, Guid unidade)
    {
        Guid perfil = await ConcessoesDeTeste.CriarPerfilAsync(fixture.Factory.Services, [permissao.Codigo]);
        await ConcessoesDeTeste.ConcederAsync(fixture.Factory.Services, conta, perfil, EscopoDaConcessao.DaUnidade(unidade));
    }

    private async Task RetificarAsync(Cenario cenario, DateTimeOffset? inscricoesAte)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        Guid processoId = cenario.Processo.ProcessoId;
        ProcessoSeletivo processo = (await ProcessoSeletivoRepositoryDeTeste.Criar(db).ObterComConfiguracaoAsync(processoId))!;
        CertameDivulgado certame = (await new CertameDivulgadoRepository(db).ObterParaMutacaoAsync(processoId, CancellationToken.None))!;
        DadosEdital dados = DadosEdital.Criar(certame.Numero!, certame.InscricoesDe, inscricoesAte ?? certame.InscricoesAte, Guid.CreateVersion7()).Value!;
        await PublicacaoDoProcessoDeTeste.PublicarRetificacaoAsync(db, processoId, processo, dados);
        await AguardarVigenciaAsync((await db.VersoesConfiguracao.Where(v => v.ProcessoSeletivoId == processoId)
            .OrderByDescending(v => v.NumeroVersao).FirstAsync()).VigenteAPartirDe);
    }

    // O novo fim é posterior à confirmação, e o teste espera ele passar para as inscrições estarem de novo encerradas.
    private async Task ReabrirAsInscricoesEAguardarOFimAsync(Cenario cenario)
    {
        DateTimeOffset novoFim = DateTimeOffset.UtcNow.AddSeconds(2);
        await RetificarAsync(cenario, novoFim);
        await AguardarVigenciaAsync(novoFim);
    }

    private static IListeningAgent ConsumidorDe(WebApplicationFactory<HostAssemblyMarker> host) =>
        host.Services.GetRequiredService<IWolverineRuntime>().Endpoints.FindListeningAgent(FilaDoCalculo)
            ?? throw new InvalidOperationException("O consumidor da fila do cálculo não foi encontrado.");

    // Todo teste que confirma espera o cálculo: a mensagem que sobra na fila seria consumida pelo host do teste seguinte.
    private Task AguardarCalculoAsync(Cenario cenario, int quantos = 1) => EsperaPorCondicao.AguardarAsync(
        async _ => (await CalculosAsync(cenario)).Count >= quantos, TimeSpan.FromSeconds(30),
        static () => Task.FromResult("A confirmação não levou ao cálculo gravado."));

    private Task AguardarNaFilaDeErrosAsync(Guid processo) => EsperaPorCondicao.AguardarAsync(
        async prazo =>
        {
            await using NpgsqlConnection banco = new(fixture.ConnectionString);
            await banco.OpenAsync(prazo);
            await using NpgsqlCommand consulta = new("""
                SELECT COUNT(*) FROM wolverine.wolverine_dead_letters
                WHERE message_type = @tipo AND position(convert_to(@processo, 'UTF8') in body) > 0
                """, banco);
            consulta.Parameters.AddWithValue("processo", processo.ToString("D"));
            consulta.Parameters.AddWithValue("tipo", typeof(ImportacaoDasNotasConfirmada).FullName!);
            return await consulta.ExecuteScalarAsync(prazo) is long quantas && quantas > 0;
        },
        TimeSpan.FromSeconds(60), static () => Task.FromResult("A mensagem do cálculo não chegou à fila de erros."));

    private Task<List<CalculoDaClassificacao>> CalculosAsync(Cenario cenario) => _apoio.NoBancoAsync(db => db.CalculosDaClassificacao
        .AsNoTracking().Where(c => c.ProcessoSeletivoId == cenario.Processo.ProcessoId).ToListAsync());

    internal static string Rota(Cenario cenario, Guid? etapa = null) =>
        $"/api/selecao/processos-seletivos/{cenario.Processo.ProcessoId}/etapas/{etapa ?? cenario.Processo.EtapaDoEnemId}/confirmacoes-da-importacao-das-notas";

    private Task<List<ConfirmacaoDaImportacaoDasNotas>> GravadasAsync(Cenario cenario) => _apoio.NoBancoAsync(db => db.ConfirmacoesDaImportacaoDasNotas
        .AsNoTracking().Where(c => c.ProcessoSeletivoId == cenario.Processo.ProcessoId).OrderBy(static c => c.ConfirmadaEm).ToListAsync());
}
