namespace Unifesspa.UniPlus.Host.IntegrationTests.Instalacao;

using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Autorizacao.Application.Abstractions;
using Unifesspa.UniPlus.Autorizacao.Domain.Entities;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;

public abstract partial class InstalacaoTestBase
{
    private protected async Task<(Guid Id, string Codigo)> ChegarAoCodigoEnviadoAsync(HttpClient executor)
    {
        Guid id = await ChegarAoDocumentoVerificadoAsync(executor);
        return (id, await PedirCodigoAsync(executor, id, Paulo));
    }

    private protected async Task<string> PedirCodigoAsync(HttpClient executor, Guid id, Persona destinatario)
    {
        await LimparCaixaAsync();
        HashSet<string> idsAnteriores = await LerIdsDasMensagensAsync(destinatario);
        await SolicitarCodigoAsync(executor, id);
        await using AsyncServiceScope scope = Fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = scope.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        byte[] resumoGravado = await LerResumoGravadoAsync(db, id);
        IResumoDeCodigoDeConfirmacao resumo = scope.ServiceProvider.GetRequiredService<IResumoDeCodigoDeConfirmacao>();
        return await AguardarCodigoNovoAsync(destinatario, idsAnteriores, id, resumoGravado, resumo);
    }

    private static async Task<byte[]> LerResumoGravadoAsync(UniPlusDbContext db, Guid id)
    {
        Instalacao instalacao = await db.Set<Instalacao>().AsNoTracking().SingleAsync(i => i.Id == id);
        instalacao.CodigoResumo.Should().NotBeNull("o pedido do código grava o resumo da instalação");
        return instalacao.CodigoResumo!.ToArray();
    }

    private async Task<HashSet<string>> LerIdsDasMensagensAsync(Persona destinatario) =>
        (await MensagensPara(destinatario)).Select(m => m.GetProperty("ID").GetString()!).ToHashSet(StringComparer.Ordinal);

    private static async Task SolicitarCodigoAsync(HttpClient executor, Guid id)
    {
        using HttpResponseMessage resposta = await EnviarAsync(executor, HttpMethod.Post, $"{Rota}/{id}/codigo");
        string conteudo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, conteudo);
        conteudo.Should().NotMatchRegex("(?<![0-9a-f])\\d{8}(?![0-9a-f])", "a resposta nunca traz o código");
    }

    private async Task<string> AguardarCodigoNovoAsync(
        Persona destinatario, HashSet<string> idsAnteriores, Guid id, byte[] resumoGravado, IResumoDeCodigoDeConfirmacao resumo)
    {
        BuscaDeCodigo busca = new();
        try
        {
            await AguardarAsync(async () => await BuscarCodigoNovoAsync(destinatario, idsAnteriores, id, resumoGravado, resumo, busca),
                "o e-mail com o código da instalação não chegou ao Mailpit");
        }
        catch (TimeoutException ex)
        {
            throw new TimeoutException($"O código da instalação não chegou para {destinatario.Email}: mensagens do destinatário: {busca.Total}; novas: {busca.Novas}; novas com o padrão: {busca.ComPadrao}.", ex);
        }

        return busca.Codigo!;
    }

    private async Task<bool> BuscarCodigoNovoAsync(
        Persona destinatario, HashSet<string> idsAnteriores, Guid id, byte[] resumoGravado,
        IResumoDeCodigoDeConfirmacao resumo, BuscaDeCodigo busca)
    {
        JsonElement[] mensagens = await MensagensPara(destinatario);
        JsonElement[] recentes = [.. mensagens.Where(m => !idsAnteriores.Contains(m.GetProperty("ID").GetString()!))];
        busca.Total = mensagens.Length;
        busca.Novas = recentes.Length;
        busca.ComPadrao = 0;
        foreach (JsonElement mensagem in recentes)
        {
            await ConferirCodigoDaMensagemAsync(mensagem, id, resumoGravado, resumo, busca);
        }

        return busca.Codigo is not null;
    }

    private static async Task ConferirCodigoDaMensagemAsync(
        JsonElement mensagem, Guid id, byte[] resumoGravado, IResumoDeCodigoDeConfirmacao resumo, BuscaDeCodigo busca)
    {
        Match encontrado = CodigoNoEmail().Match(mensagem.GetProperty("Text").GetString() ?? string.Empty);
        if (!encontrado.Success)
        {
            return;
        }

        busca.ComPadrao++;
        string candidato = encontrado.Groups[1].Value;
        byte[] calculado = await resumo.ResumirAsync(id, candidato);
        if (CryptographicOperations.FixedTimeEquals(resumoGravado, calculado))
        {
            busca.Codigo ??= candidato;
        }
    }

    private sealed class BuscaDeCodigo
    {
        public string? Codigo { get; set; }
        public int Total { get; set; }
        public int Novas { get; set; }
        public int ComPadrao { get; set; }
    }

    [GeneratedRegex("código de confirmação é (\\d{8})\\.")]
    private protected static partial Regex CodigoNoEmail();

    private protected async Task<JsonElement[]> MensagensPara(Persona destinatario)
    {
        using HttpClient mailpit = new() { BaseAddress = Fixture.ApiDoMailpit };
        JsonElement lista = await mailpit.GetFromJsonAsync<JsonElement>("/api/v1/messages");
        List<JsonElement> completas = [];
        IEnumerable<string> idsDoDestinatario = lista.GetProperty("messages").EnumerateArray()
            .Where(resumo => resumo.GetProperty("To").EnumerateArray().Any(t => string.Equals(
                t.GetProperty("Address").GetString(), destinatario.Email, StringComparison.OrdinalIgnoreCase)))
            .OrderByDescending(resumo => resumo.GetProperty("Created").GetDateTimeOffset())
            .Select(resumo => resumo.GetProperty("ID").GetString()!);
        foreach (string idDaMensagem in idsDoDestinatario)
        {
            completas.Add(await mailpit.GetFromJsonAsync<JsonElement>($"/api/v1/message/{idDaMensagem}"));
        }

        return [.. completas];
    }

    private protected async Task LimparCaixaAsync()
    {
        using HttpClient mailpit = new() { BaseAddress = Fixture.ApiDoMailpit };
        using HttpResponseMessage resposta = await mailpit.DeleteAsync(new Uri("/api/v1/messages", UriKind.Relative));
        resposta.EnsureSuccessStatusCode();
    }
}
