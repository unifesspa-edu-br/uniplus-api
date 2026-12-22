namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

using static ProcessoComHabilitacaoDeTeste;

[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class RecusasDoRascunhoDaConvocacaoEndpointTests(CascadingFixture fixture)
{
    private const string Habilitacao = FormulariosDoProcessoDeTeste.Habilitacao;
    private const string ForaDoPrazo = "uniplus.selecao.formulario_processo.envio_fora_do_prazo";

    private static readonly object Rascunho = new
    {
        grupos = new Dictionary<string, object[]> { [GrupoDaFamilia] = [new { id = "pessoa-1", respostas = new Dictionary<string, string> { ["RENDA_DO_MEMBRO"] = "1000" } }] },
    };

    [Fact(DisplayName = "Sem If-Match, com o malformado e com o desatualizado, nada se grava")]
    public async Task Salvar_SemEstadoAtual_Recusa()
    {
        await using CandidataInscritaDeTeste candidata = await InscreverAsync(nameof(Salvar_SemEstadoAtual_Recusa));
        Guid convocacao = await ConvocarAsync(candidata);
        string antigo = await ETagAsync(candidata, convocacao);
        await ConferirAsync(candidata.SalvarAsync(convocacao, Habilitacao, Rascunho, antigo), HttpStatusCode.OK, null);
        (int Preenchimentos, int Respostas, int Pessoas, int Aceites) antes = await candidata.ContarGravadosAsync();

        await ConferirAsync(candidata.SalvarAsync(convocacao, Habilitacao, Rascunho, null), HttpStatusCode.PreconditionRequired, "uniplus.selecao.inscricao.precondicao_requerida");
        await ConferirAsync(candidata.SalvarAsync(convocacao, Habilitacao, Rascunho, antigo), HttpStatusCode.PreconditionFailed, "uniplus.selecao.inscricao.precondicao_falhou");
        using HttpResponseMessage malformado = await candidata.SalvarAsync(convocacao, Habilitacao, Rascunho, "sem-aspas");
        malformado.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        (await candidata.ContarGravadosAsync()).Should().Be(antes);
    }

    [Fact(DisplayName = "Depois do prazo da chamada, o rascunho é recusado e nada se grava")]
    public async Task Salvar_PeriodoEncerrado_Recusa()
    {
        await using CandidataInscritaDeTeste candidata = await InscreverAsync(nameof(Salvar_PeriodoEncerrado_Recusa));
        Guid convocacao = await ConvocarAsync(candidata);
        string etag = await ETagAsync(candidata, convocacao);
        (int Preenchimentos, int Respostas, int Pessoas, int Aceites) antes = await candidata.ContarGravadosAsync();
        candidata.IrPara(FimDoEnvio.AddMinutes(1));

        await ConferirAsync(candidata.SalvarAsync(convocacao, Habilitacao, Rascunho, etag), HttpStatusCode.UnprocessableEntity, ForaDoPrazo);

        (await candidata.ContarGravadosAsync()).Should().Be(antes);
        (await ETagAsync(candidata, convocacao)).Should().Be(etag, "a recusa não avança a revisão da inscrição");
    }

    [Fact(DisplayName = "A convocação de outra inscrição responde como inexistente")]
    public async Task Salvar_ConvocacaoAlheia_Retorna404()
    {
        await using CandidataInscritaDeTeste candidata = await InscreverAsync(nameof(Salvar_ConvocacaoAlheia_Retorna404));
        IReadOnlyList<Guid> convocacoes = await candidata.ConvocarAsync("LB_EP", candidata.InscricaoId, Guid.CreateVersion7());
        string etag = await ETagAsync(candidata, convocacoes[0]);

        await ConferirAsync(candidata.SalvarAsync(convocacoes[1], Habilitacao, Rascunho, etag),
            HttpStatusCode.NotFound, "uniplus.selecao.preenchimento_da_convocacao.convocacao_nao_encontrada");
    }

    [Fact(DisplayName = "Com a inscrição cancelada, o rascunho é recusado")]
    public async Task Salvar_InscricaoCancelada_Recusa()
    {
        await using CandidataInscritaDeTeste candidata = await InscreverAsync(nameof(Salvar_InscricaoCancelada_Recusa));
        Guid convocacao = await ConvocarAsync(candidata);
        string etag = await ETagAsync(candidata, convocacao);
        await candidata.CancelarAsync();

        await ConferirAsync(candidata.SalvarAsync(convocacao, Habilitacao, Rascunho, etag),
            HttpStatusCode.UnprocessableEntity, "uniplus.selecao.inscricao.inscricao_cancelada");
    }

    [Theory(DisplayName = "O rascunho espera quem está alterando o período da chamada e decide pelo período novo")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Salvar_PeriodoEmAlteracao_EsperaEDecidePeloNovo(bool prorroga)
    {
        await using CandidataInscritaDeTeste candidata = await InscreverAsync($"{nameof(Salvar_PeriodoEmAlteracao_EsperaEDecidePeloNovo)}-{prorroga}");
        Guid convocacao = await ConvocarAsync(candidata);
        string etag = await ETagAsync(candidata, convocacao);
        candidata.IrPara(prorroga ? FimDoEnvio.AddDays(1) : FimDoEnvio.AddDays(-1));
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        await using IDbContextTransaction alteracao = await db.Database.BeginTransactionAsync();
        await TravarEMudarFimAsync(escopo.ServiceProvider, candidata.Processo.Id, prorroga ? FimDoEnvio.AddDays(5) : FimDoEnvio.AddDays(-2));

        Task<HttpResponseMessage> salvar = candidata.SalvarAsync(convocacao, Habilitacao, Rascunho, etag);
        await EsperarBloqueioAsync(db, salvar);
        await alteracao.CommitAsync();

        await ConferirAsync(salvar, prorroga ? HttpStatusCode.OK : HttpStatusCode.UnprocessableEntity, prorroga ? null : ForaDoPrazo);
    }

    private static async Task TravarEMudarFimAsync(IServiceProvider servicos, Guid processoId, DateTimeOffset fim)
    {
        await servicos.GetRequiredService<IProcessoSeletivoRepository>().TravarAsync(processoId);
        int alteradas = await servicos.GetRequiredService<UniPlusDbContext>().Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE ingresso.chamadas SET fim_do_envio = {fim} WHERE processo_seletivo_id = {processoId}");
        alteradas.Should().Be(1);
    }

    /// <summary>Só segue quando a gravação está parada, no banco, atrás da transação que altera o período.</summary>
    private async Task EsperarBloqueioAsync(UniPlusDbContext daAlteracao, Task salvar)
    {
        int processoDoBanco = await daAlteracao.Database.SqlQuery<int>($"SELECT pg_backend_pid() AS \"Value\"").SingleAsync();
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        bool bloqueada = false;
        for (int tentativa = 0; tentativa < 100 && !bloqueada; tentativa++)
        {
            await Task.Delay(20);
            bloqueada = await HaQuemEspereAsync(db, processoDoBanco);
        }

        bloqueada.Should().BeTrue("a gravação espera a trava do processo");
        salvar.IsCompleted.Should().BeFalse("a gravação só decide depois de a alteração do período terminar");
    }

    private static Task<bool> HaQuemEspereAsync(UniPlusDbContext db, int processoDoBanco) => db.Database.SqlQuery<bool>(
        $"SELECT EXISTS (SELECT 1 FROM pg_stat_activity WHERE {processoDoBanco} = ANY(pg_blocking_pids(pid))) AS \"Value\"").SingleAsync();

    private Task<CandidataInscritaDeTeste> InscreverAsync(string nomeDoProcesso) => CandidataInscritaDeTeste.CriarAsync(fixture, nomeDoProcesso);

    private static async Task<Guid> ConvocarAsync(CandidataInscritaDeTeste candidata) =>
        (await candidata.ConvocarAsync("LB_EP", candidata.InscricaoId))[0];

    private static async Task<string> ETagAsync(CandidataInscritaDeTeste candidata, Guid convocacao)
    {
        using HttpResponseMessage aberto = await candidata.AbrirAsync(convocacao, Habilitacao);
        aberto.StatusCode.Should().Be(HttpStatusCode.OK, await aberto.Content.ReadAsStringAsync());
        return aberto.Headers.ETag!.ToString();
    }

    private static async Task ConferirAsync(Task<HttpResponseMessage> pedido, HttpStatusCode status, string? codigo)
    {
        using HttpResponseMessage resposta = await pedido;
        JsonElement corpo = await resposta.Content.ReadFromJsonAsync<JsonElement>();
        resposta.StatusCode.Should().Be(status, corpo.ToString());
        if (codigo is not null)
        {
            corpo.GetProperty("code").GetString().Should().Be(codigo);
        }
    }
}
