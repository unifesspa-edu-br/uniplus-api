namespace Unifesspa.UniPlus.Host.IntegrationTests.Email;

using System.Net.Http.Json;
using System.Text.Json;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Application.Abstractions.Email;
using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.Email;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;

internal static class PedidosDeEmailDeTeste
{
    public static Task<int> ContarAceitosSemConteudoAsync(UniPlusDbContext db, Guid id) => db.Database
        .SqlQuery<int>($"SELECT count(*)::int AS \"Value\" FROM plataforma.pedidos_de_email WHERE id = {id} AND situacao = 1 AND conteudo_cifrado IS NULL").SingleAsync();

    public static async Task<int> ContarMensagensAsync(Uri apiDoMailpit, string assunto)
    {
        using HttpClient mailpit = new() { BaseAddress = apiDoMailpit };
        return (await BuscarPorAssuntoAsync(mailpit, assunto)).Count;
    }

    public static async Task<IReadOnlyList<JsonElement>> BuscarPorAssuntoAsync(HttpClient mailpit, string assunto)
    {
        JsonElement lista = await mailpit.GetFromJsonAsync<JsonElement>("/api/v1/messages");
        return lista.GetProperty("messages").EnumerateArray()
            .Where(m => string.Equals(m.GetProperty("Subject").GetString(), assunto, StringComparison.Ordinal)).ToArray();
    }

    public static async Task<EntregarEmail> RegistrarAsync(IServiceProvider servicos, EnviarEmail email)
    {
        await using AsyncServiceScope escopo = servicos.CreateAsyncScope();
        UniPlusDbContext contexto = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        await using IDbContextTransaction transacao = await contexto.Database.BeginTransactionAsync();
        IReadOnlyList<EntregarEmail> pedidos = await escopo.ServiceProvider.GetRequiredService<IRegistroDePedidosDeEmail>()
            .RegistrarAsync([email], CancellationToken.None);
        await transacao.CommitAsync();
        return pedidos.Single();
    }

    public static async Task<EnviarEmail> LerAsync(IServiceProvider servicos, EntregarEmail referencia)
    {
        await using AsyncServiceScope escopo = servicos.CreateAsyncScope();
        UniPlusDbContext contexto = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        byte[]? conteudo = await contexto.Set<PedidoDeEmail>().Where(p => p.Id == referencia.Referencia && p.Finalidade == referencia.Finalidade)
            .Select(p => p.ConteudoCifrado).SingleAsync();
        PedidoDeEmail pedido = new() { Id = referencia.Referencia, Finalidade = referencia.Finalidade, ConteudoCifrado = conteudo };
        return await pedido.LerConteudoAsync(escopo.ServiceProvider.GetRequiredService<IUniPlusEncryptionService>());
    }
}
