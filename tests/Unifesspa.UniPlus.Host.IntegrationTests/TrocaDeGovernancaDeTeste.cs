namespace Unifesspa.UniPlus.Host.IntegrationTests;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Autorizacao.Domain.Entities;
using Unifesspa.UniPlus.Autorizacao.Domain.Enums;
using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;
using Unifesspa.UniPlus.Autorizacao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;

internal static class TrocaDeGovernancaDeTeste
{
    internal static async Task TrocarAsync(IServiceProvider servicos, string contaId, string email, TipoDeGovernanca anterior, TipoDeGovernanca seguinte)
    {
        await using AsyncServiceScope escopo = servicos.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        Guid perfilId = ConcessoesDeTeste.PerfilDe(anterior);
        Concessao concessao = await db.Concessoes.SingleAsync(c => c.BeneficiarioEmissor == TestAuthHandler.DefaultIssuer
            && c.BeneficiarioContaId == contaId && c.PerfilId == perfilId && c.RevogadaEm == null);
        DateTimeOffset agora = escopo.ServiceProvider.GetRequiredService<TimeProvider>().GetUtcNow();
        concessao.Revogar(new AtoDoAgente(new Identidade(TestAuthHandler.DefaultIssuer, "concessao.de.teste"), agora), "Mudança de função.").IsSuccess.Should().BeTrue();
        await db.SaveChangesAsync();
        await ConcessoesDeTeste.ConcederGovernancaAsync(servicos, contaId, seguinte, email);
    }
}
