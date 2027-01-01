namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Net;
using System.Security.Cryptography;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Npgsql;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.ProcessosDeInscricaoDeTeste;

/// <summary>O envio da inscrição com o índice cego do CPF sem resposta do Vault: falha sem gravar, solta a trava e a mesma chave repete com sucesso.</summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class EnvioDaInscricaoComVaultSemRespostaTests(CascadingFixture fixture)
{
    [Fact]
    public async Task Enviar_ComVaultSemResposta_FalhaSemGravarSoltaATravaERepeteComSucesso()
    {
        IndiceCegoDeTeste indice = new();
        await using WebApplicationFactory<HostAssemblyMarker> host = CriarHost(indice);
        using HttpClient cliente = host.CreateClient();
        ProcessoSeletivo processo = NovoProcessoDeInscricao(nameof(Enviar_ComVaultSemResposta_FalhaSemGravarSoltaATravaERepeteComSucesso));
        await PublicarAsync(processo);
        JsonElement inicio = await InscricaoPelaBordaDeTeste.IniciarAsync(cliente, processo.Id);
        string chave = Guid.CreateVersion7().ToString("N");

        indice.Falhar(true);
        await ConferirPrimeiroEnvioFalhoAsync(host, cliente, processo, inicio, chave);
        indice.Falhar(false);
        await ConferirRepitaComSucessoAsync(cliente, processo, inicio, chave);
    }

    private static async Task ConferirPrimeiroEnvioFalhoAsync(
        WebApplicationFactory<HostAssemblyMarker> host, HttpClient cliente, ProcessoSeletivo processo, JsonElement inicio, string chave)
    {
        using HttpResponseMessage falhou = await EnviarAsync(cliente, processo, inicio, chave);
        await ConferirFalhaDeCifraAsync(falhou);
        await ConferirNadaGravadoAsync(host.Services, processo.Id);
        await ConferirTravaSoltaAsync(host.Services, processo.Id);
    }

    private static async Task ConferirRepitaComSucessoAsync(HttpClient cliente, ProcessoSeletivo processo, JsonElement inicio, string chave)
    {
        using HttpResponseMessage repetida = await EnviarAsync(cliente, processo, inicio, chave);
        repetida.StatusCode.Should().Be(HttpStatusCode.OK, await repetida.Content.ReadAsStringAsync());
    }

    private static Task<HttpResponseMessage> EnviarAsync(HttpClient cliente, ProcessoSeletivo processo, JsonElement inicio, string chave) =>
        InscricaoPelaBordaDeTeste.EnviarAsync(cliente, HttpMethod.Post,
            $"/api/selecao/processos-seletivos/{processo.Id}/inscricao/envio", "recibo-da-inscricao",
            CenarioDeInscricaoPublicada.PedidoDeEnvio(processo, new Dictionary<string, JsonElement>()),
            inicio.GetProperty("eTag").GetString(), chave);

    private static async Task ConferirFalhaDeCifraAsync(HttpResponseMessage resposta)
    {
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.InternalServerError, corpo);
        using JsonDocument json = JsonDocument.Parse(corpo);
        json.RootElement.GetProperty("code").GetString().Should().Be("uniplus.internal.unexpected");
        corpo.ToLowerInvariant().Should().NotContain("vault");
        corpo.Should().NotContain("não chegou dentro do prazo");
    }

    private static async Task ConferirNadaGravadoAsync(IServiceProvider servicos, Guid processoId)
    {
        InscricaoRecord inscricao = await EstadoDaRetificacaoNoBanco.ConsultarAsync(servicos, db => db.Inscricoes
            .AsNoTracking().SingleAsync(i => i.ProcessoSeletivoId == processoId));
        inscricao.Situacao.Should().Be(SituacaoInscricao.Rascunho, "o envio falhou; a inscrição continua rascunho");
        (await EstadoDaRetificacaoNoBanco.ConsultarAsync(servicos, db => db.ComprovantesInscricao
            .AnyAsync(c => c.InscricaoId == inscricao.Id))).Should().BeFalse("nenhum comprovante foi gravado");
        (await EstadoDaRetificacaoNoBanco.MensagensPendentesQueCitamAsync(servicos, inscricao.Id)).Should().Be(0, "nenhuma mensagem de saída foi gravada");
    }

    private static async Task ConferirTravaSoltaAsync(IServiceProvider servicos, Guid processoId)
    {
        await using AsyncServiceScope escopo = servicos.CreateAsyncScope();
        string connectionString = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>().Database.GetConnectionString()!;
        await using NpgsqlConnection conexao = new(connectionString);
        await conexao.OpenAsync();
        await using NpgsqlCommand comando = new("SELECT 1 FROM selecao.processos_seletivos WHERE id = @id FOR NO KEY UPDATE NOWAIT", conexao);
        comando.Parameters.AddWithValue("id", processoId);
        Func<Task> travar = async () => { await comando.ExecuteNonQueryAsync(); };
        await travar.Should().NotThrowAsync("a trava do envio foi solta; o processo pode ser alterado");
    }

    private async Task PublicarAsync(ProcessoSeletivo processo)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        await PublicacaoDoProcessoDeTeste.PublicarEDivulgarAsync(db, processo, relogio: CenarioDeInscricaoPublicada.DentroDoPeriodo);
    }

    private WebApplicationFactory<HostAssemblyMarker> CriarHost(IndiceCegoDeTeste indice) => fixture.Factory.WithWebHostBuilder(builder =>
        builder.ConfigureTestServices(services =>
        {
            services.TrocarServicoDeTeste(ServiceDescriptor.Singleton<TimeProvider>(CenarioDeInscricaoPublicada.DentroDoPeriodo));
            services.TrocarServicoDeTeste(ServiceDescriptor.Singleton<IConferenciaEnderecoGeo>(CenarioDeInscricaoPublicada.GeoQueConfirma()));
            services.TrocarServicoDeTeste(ServiceDescriptor.Singleton<IUniPlusBlindIndexService>(indice));
        }));

    /// <summary>O índice cego do CPF em teste: funciona até <see cref="Falhar"/>, depois falha como tempo esgotado no Vault.</summary>
    private sealed class IndiceCegoDeTeste : IUniPlusBlindIndexService
    {
        private volatile bool _falhar;

        internal void Falhar(bool falhar) => _falhar = falhar;

        public Task<byte[]> ComputarAsync(string keyName, ReadOnlyMemory<byte> valor, CancellationToken cancellationToken = default)
        {
            if (_falhar)
                throw new EncryptionFailureException(keyName, new TaskCanceledException("A resposta do serviço de cifra não chegou dentro do prazo."));

            return Task.FromResult(SHA256.HashData(valor.ToArray()));
        }
    }
}
