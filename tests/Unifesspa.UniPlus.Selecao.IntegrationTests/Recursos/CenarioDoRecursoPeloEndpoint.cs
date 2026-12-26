namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

using Npgsql;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.PublicacoesComContexto;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// O PSR com o resultado preliminar da classificação publicado, o prazo de recurso aberto e a inscrição da candidata enviada. As
/// requisições passam pela API inteira, com o edital publicado sem a homologação das inscrições; só o relógio é trocado.
/// </summary>
internal sealed class CenarioDoRecursoPeloEndpoint : IAsyncDisposable
{
    private readonly WebApplicationFactory<HostAssemblyMarker> _host;
    private readonly HttpClient _cliente;

    private CenarioDoRecursoPeloEndpoint(WebApplicationFactory<HostAssemblyMarker> host, FakeTimeProvider relogio)
    {
        _host = host;
        Relogio = relogio;
        _cliente = host.CreateClient();
    }

    internal FakeTimeProvider Relogio { get; }

    internal Guid ProcessoId { get; private set; }

    internal Guid PrazoId { get; private set; }

    internal string Conexao { get; private set; } = string.Empty;

    private string Recursos => $"/api/selecao/processos-seletivos/{ProcessoId}/inscricao/recursos";

    internal static async Task<CenarioDoRecursoPeloEndpoint> CriarAsync(CascadingFixture fixture)
    {
        FakeTimeProvider relogio = new(RecursoContraAClassificacaoDoPsr.PublicadoEm.AddHours(1));
        CenarioDoRecursoPeloEndpoint cenario = new(
            fixture.Factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            {
                services.TrocarServicoDeTeste(ServiceDescriptor.Singleton<TimeProvider>(relogio));
            })), relogio);
        await cenario.PrepararAsync();

        return cenario;
    }

    internal Task<HttpResponseMessage> ApresentarAsync(RecursoRequest pedido, string? chave = null) =>
        InscricaoPelaBordaDeTeste.EnviarAsync(_cliente, HttpMethod.Post, $"{Recursos}/{PrazoId}", "recibo-do-recurso", pedido, null, chave);

    internal Task<HttpResponseMessage> AlterarAsync(RecursoRequest pedido, string? etag) =>
        InscricaoPelaBordaDeTeste.EnviarAsync(_cliente, HttpMethod.Put, $"{Recursos}/{PrazoId}", "recibo-do-recurso", pedido, etag, null);

    internal Task<HttpResponseMessage> ListarAsync() => ConsultarAsync(Recursos, "recursos-da-inscricao");

    internal Task<HttpResponseMessage> ObterAsync() => ConsultarAsync($"{Recursos}/{PrazoId}", "recurso");

    internal Task<HttpResponseMessage> ObterFormularioAsync() => ConsultarAsync($"{Recursos}/{PrazoId}/formulario", "formulario-do-recurso");

    internal Task<HttpResponseMessage> ListarVersoesAsync() => ConsultarAsync($"{Recursos}/{PrazoId}/versoes", "versoes-do-recurso");

    internal Task<HttpResponseMessage> ObterComprovanteAsync(int versao) =>
        ConsultarAsync($"{Recursos}/{PrazoId}/versoes/{versao}", "comprovante-do-recurso");

    /// <summary>A mesma consulta do recurso, feita por outra pessoa autenticada.</summary>
    internal async Task<HttpResponseMessage> ObterComoOutraPessoaAsync()
    {
        using HttpRequestMessage pedido = new(HttpMethod.Get, new Uri($"{Recursos}/{PrazoId}", UriKind.Relative));
        InscricaoPelaBordaDeTeste.PrepararRequest(pedido, "recurso");
        pedido.Headers.Remove(TestAuthHandler.CpfHeader);
        pedido.Headers.Remove(TestAuthHandler.UserIdHeader);
        pedido.Headers.Add(TestAuthHandler.CpfHeader, PersonasDeTeste.KevinCarvalho.Valor);
        pedido.Headers.Add(TestAuthHandler.UserIdHeader, "outra-conta");

        return await _cliente.SendAsync(pedido);
    }

    internal static async Task<JsonElement> LerAsync(HttpResponseMessage resposta, HttpStatusCode esperado)
    {
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(esperado, corpo);

        return JsonDocument.Parse(corpo).RootElement.Clone();
    }

    public async ValueTask DisposeAsync()
    {
        _cliente.Dispose();
        await _host.DisposeAsync();
    }

    private Task<HttpResponseMessage> ConsultarAsync(string rota, string recurso) =>
        InscricaoPelaBordaDeTeste.EnviarAsync(_cliente, HttpMethod.Get, rota, recurso, null, null, null);

    private async Task PrepararAsync()
    {
        CenarioDasPublicacoesComContexto processo = new();
        ProcessoId = processo.Processo;
        await using AsyncServiceScope escopo = _host.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        Conexao = banco.Database.GetConnectionString()!;
        await using (NpgsqlConnection conexao = new(Conexao))
        {
            await conexao.OpenAsync();
            await processo.PrepararOProcessoAsync(conexao);
        }

        PrazoId = PublicarOPreliminar(banco, processo);
        await EnviarAInscricaoAsync(escopo.ServiceProvider);
        await banco.SaveChangesAsync();
    }

    private static Guid PublicarOPreliminar(UniPlusDbContext banco, CenarioDasPublicacoesComContexto processo)
    {
        byte[] publicado = File.ReadAllBytes(Path.Join(
            AppContext.BaseDirectory, "Canonicalization", "Fixtures", "historicos-prd", "psr-publicado-em-producao.envelope.json"));
        VersaoConfiguracao edital = RecursoContraAClassificacaoDoPsr.Edital(
            processo.Processo, RecursoContraAClassificacaoDoPsr.SemHomologacao(publicado));
        AtoDoProcesso ato = RecursoContraAClassificacaoDoPsr.ResultadoPreliminar(edital, processo.Documento);
        PrazoDeRecurso prazo = RecursoContraAClassificacaoDoPsr.Prazo(ato, edital);
        banco.AddRange(edital, ato, prazo);

        return prazo.Id;
    }

    private async Task EnviarAInscricaoAsync(IServiceProvider servicos)
    {
        Inscricao inscricao = CenarioDaInscricaoGravada.NovaInscricao(
            PersonasDeTeste.FernandaDrumond, ProcessoId, InscricaoPelaBordaDeTeste.Dono);
        ComprovanteInscricao comprovante = CenarioDaInscricaoGravada.Enviar(inscricao, Guid.NewGuid().ToString("N")[..12]).Value!;
        await servicos.GetRequiredService<IInscricaoRepository>().AdicionarAsync(inscricao);
        await servicos.GetRequiredService<IComprovanteDaInscricaoRepository>().AdicionarComprovanteAsync(comprovante);
    }
}
