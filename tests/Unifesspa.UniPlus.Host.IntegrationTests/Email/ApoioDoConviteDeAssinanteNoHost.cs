namespace Unifesspa.UniPlus.Host.IntegrationTests.Email;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Configuracao.Application.Permissoes;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.OrganizacaoInstitucional.Domain.Entities;
using Unifesspa.UniPlus.OrganizacaoInstitucional.Domain.Enums;
using Unifesspa.UniPlus.OrganizacaoInstitucional.Domain.ValueObjects;
using Unifesspa.UniPlus.OrganizacaoInstitucional.Infrastructure.Persistence;

/// <summary>
/// O que os testes do convite de assinante usam no host real: a unidade ativa, a permissão do gestor na unidade, as
/// chamadas à API do cadastro e as leituras do banco e do Mailpit.
/// </summary>
internal sealed class ApoioDoConviteDeAssinanteNoHost(MonolitoComMailpitFixture fixture)
{
    public const string Gestor = "gestor.de.assinantes";
    public const string NomeDaPessoa = "Fulana de Tal Sobrenome";
    public const string Telefone = "(94) 99999-0000";
    public const string TelefoneNormalizado = "94999990000";

    private IServiceProvider Servicos => fixture.Factory.Services;

    public async Task<(Guid UnidadeId, string NomeDaUnidade)> PrepararGestorNaUnidadeAsync()
    {
        Unidade unidade = NovaUnidade(Guid.NewGuid().ToString("N")[..8]);
        await GravarUnidadeAsync(unidade);
        await ConcederGestorNaUnidadeAsync(unidade.Id);
        return (unidade.Id, unidade.Nome);
    }

    private static Unidade NovaUnidade(string sufixo) =>
        Unidade.Criar(
            $"Centro de Estudos {sufixo}",
            new IdentificadoresDaUnidade($"ceps-{sufixo}", $"C{sufixo}".ToUpperInvariant(), $"PD{sufixo}".ToUpperInvariant(), null),
            CidadeDaUnidade.Nenhuma,
            new VigenciaDaUnidade(new DateOnly(2026, 1, 1), null),
            null,
            TipoUnidade.Centro,
            true).Value ?? throw new InvalidOperationException("Unidade de teste inválida.");

    private async Task GravarUnidadeAsync(Unidade unidade)
    {
        await using AsyncServiceScope escopo = Servicos.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        db.Unidades.Add(unidade);
        await db.SaveChangesAsync();
    }

    private async Task ConcederGestorNaUnidadeAsync(Guid unidadeId)
    {
        await ConcessoesDeTeste.RemoverDaPessoaAsync(Servicos, Gestor);
        await ConcessoesDeTeste.ConcederPermissoesNaUnidadeAsync(Servicos, Gestor, unidadeId, PermissaoConfiguracao.AssinantesManter.Codigo);
    }

    public async Task<(Guid Id, string Selo)> CadastrarAsync(Guid unidadeId, string cpf, string email)
    {
        using HttpResponseMessage resposta = await EnviarAsync(
            HttpMethod.Post, $"/api/configuracao/unidades/{unidadeId}/assinantes", new { nome = NomeDaPessoa, cpf, email, telefone = Telefone }, null);
        resposta.StatusCode.Should().Be(HttpStatusCode.Created);
        return (IdDa(await resposta.Content.ReadFromJsonAsync<JsonElement>()), resposta.Headers.ETag?.Tag ?? throw new InvalidOperationException("ETag da resposta não encontrada."));
    }

    public async Task<string> AlterarEmailAsync(Guid unidadeId, Guid id, string selo, string novoEmail)
    {
        using HttpResponseMessage resposta = await EnviarAsync(
            HttpMethod.Patch, $"/api/configuracao/unidades/{unidadeId}/assinantes/{id}", new { email = novoEmail }, selo);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK);
        return resposta.Headers.ETag?.Tag ?? throw new InvalidOperationException("ETag da resposta não encontrada.");
    }

    public async Task<string> ReenviarConviteAsync(Guid unidadeId, Guid id, string selo)
    {
        using HttpResponseMessage resposta = await EnviarAsync(
            HttpMethod.Post, $"/api/configuracao/unidades/{unidadeId}/assinantes/{id}/reenvio-do-convite", null, selo);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK);
        return resposta.Headers.ETag?.Tag ?? throw new InvalidOperationException("ETag da resposta não encontrada.");
    }

    public async Task<Guid> ReferenciaDoConviteAsync(Guid id)
    {
        await using AsyncServiceScope escopo = Servicos.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        return await db.Database
            .SqlQuery<Guid>($"SELECT referencia_do_convite AS \"Value\" FROM configuracao.cadastros_de_assinantes WHERE id = {id}").SingleAsync();
    }

    public async Task<Guid> PedidoDoAvisoAsync(Guid id)
    {
        await using AsyncServiceScope escopo = Servicos.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        return await db.Database
            .SqlQuery<Guid>($"SELECT aviso_de_aceite_id AS \"Value\" FROM configuracao.cadastros_de_assinantes WHERE id = {id}").SingleAsync();
    }

    /// <summary>0 pendente, 1 aceito pelo servidor de e-mail, 4 cancelado.</summary>
    public async Task<int> SituacaoDoPedidoAsync(Guid pedido)
    {
        await using AsyncServiceScope escopo = Servicos.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        return await db.Database.SqlQuery<int>($"SELECT situacao AS \"Value\" FROM plataforma.pedidos_de_email WHERE id = {pedido}").SingleAsync();
    }

    public async Task<IReadOnlyList<JsonElement>> MensagensParaAsync(string destinatario)
    {
        using HttpClient mailpit = new() { BaseAddress = fixture.ApiDoMailpit };
        JsonElement lista = await mailpit.GetFromJsonAsync<JsonElement>("/api/v1/messages");
        return [.. lista.GetProperty("messages").EnumerateArray()
            .Where(m => m.GetProperty("To").EnumerateArray().Any(t => t.GetProperty("Address").GetString() == destinatario))];
    }

    public async Task<JsonElement> AguardarMensagemParaAsync(string destinatario, TimeSpan limite)
    {
        DateTime fim = DateTime.UtcNow + limite;
        while (DateTime.UtcNow < fim)
        {
            if (await PrimeiraMensagemParaAsync(destinatario) is { } mensagem)
            {
                return mensagem;
            }

            await Task.Delay(TimeSpan.FromMilliseconds(500));
        }

        throw new TimeoutException($"O convite para '{destinatario}' não chegou ao Mailpit em {limite}.");
    }

    private async Task<JsonElement?> PrimeiraMensagemParaAsync(string destinatario)
    {
        IReadOnlyList<JsonElement> mensagens = await MensagensParaAsync(destinatario);
        return mensagens.Count == 0 ? null : await LerMensagemAsync(mensagens[0].GetProperty("ID").GetString() ?? throw new InvalidOperationException("ID da mensagem não encontrado."));
    }

    private async Task<JsonElement> LerMensagemAsync(string id)
    {
        using HttpClient mailpit = new() { BaseAddress = fixture.ApiDoMailpit };
        return await mailpit.GetFromJsonAsync<JsonElement>($"/api/v1/message/{id}");
    }

    private async Task<HttpResponseMessage> EnviarAsync(HttpMethod metodo, string url, object? corpo, string? ifMatch)
    {
        using HttpClient client = fixture.Factory.CreateClient();
        using HttpRequestMessage request = NovoPedido(metodo, url, corpo, ifMatch);
        return await client.SendAsync(request);
    }

    private static HttpRequestMessage NovoPedido(HttpMethod metodo, string url, object? corpo, string? ifMatch)
    {
        HttpRequestMessage request = new(metodo, new Uri(url, UriKind.Relative)) { Content = corpo is null ? null : JsonContent.Create(corpo) };
        request.Headers.Add("Authorization", $"{TestAuthHandler.AuthorizationScheme} {TestAuthHandler.TokenValue}");
        request.Headers.Add(TestAuthHandler.UserIdHeader, Gestor);
        if (metodo == HttpMethod.Post && corpo is not null)
        {
            request.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());
        }

        return ifMatch is null ? request : ComIfMatch(request, ifMatch);
    }

    private static HttpRequestMessage ComIfMatch(HttpRequestMessage request, string ifMatch)
    {
        request.Headers.TryAddWithoutValidation("If-Match", ifMatch);
        return request;
    }

    private static Guid IdDa(JsonElement corpo) => corpo.GetProperty("id").GetGuid();
}
