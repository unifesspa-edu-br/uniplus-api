namespace Unifesspa.UniPlus.Host.IntegrationTests.Email;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Application.Abstractions.Email;
using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.Email;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;

internal static class PedidosDeEmailDeTeste
{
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
        IRepositorioDosPedidosDeEmail repositorio = escopo.ServiceProvider.GetRequiredService<IRepositorioDosPedidosDeEmail>();
        byte[]? conteudo = await repositorio.LerConteudoAsync(referencia.Referencia, CancellationToken.None);
        PedidoDeEmail pedido = new() { Id = referencia.Referencia, Finalidade = referencia.Finalidade, ConteudoCifrado = conteudo };
        return await pedido.LerConteudoAsync(escopo.ServiceProvider.GetRequiredService<IUniPlusEncryptionService>());
    }
}
