namespace Unifesspa.UniPlus.Autorizacao.IntegrationTests.Concessoes;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Autorizacao.Domain.Entities;
using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;
using Unifesspa.UniPlus.Autorizacao.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Kernel.Domain.Enums;

[Collection(AutorizacaoEndpointCollection.Name)]
public sealed class ConcessoesDeTesteSimultaneasTests(AutorizacaoEndpointFixture fixture)
{
    [Fact]
    public async Task ConcederAsync_ChamadasSimultaneas_DevolveMesmaConcessao()
    {
        IServiceProvider servicos = fixture.Factory.Services;
        Guid perfil = await ConcessoesDeTeste.CriarPerfilAsync(servicos, "teste:inscricoes:operar");
        Guid unidade = Guid.CreateVersion7();
        string conta = $"pessoa.teste.{Guid.CreateVersion7():N}";
        Guid[] ids = await ConcederSimultaneamenteAsync(servicos, conta, perfil, unidade);
        Guid idPersistido = await ObterConcessaoAsync(servicos, conta, perfil, unidade);
        ids.Should().AllBeEquivalentTo(idPersistido);
    }

    private static async Task<Guid[]> ConcederSimultaneamenteAsync(IServiceProvider servicos, string conta, Guid perfil, Guid unidade)
    {
        InicioSimultaneoDeTeste inicio = new(2);
        (Guid perfil, EscopoDaConcessao escopo) concessao = (perfil, EscopoDaConcessao.DaUnidade(unidade));
        Task<Guid> primeira = ConcederAoMesmoTempoAsync(inicio, servicos, conta, concessao);
        Task<Guid> segunda = ConcederAoMesmoTempoAsync(inicio, servicos, conta, concessao);
        // A barreira alinha a largada, sem forçar a violação do índice; o teste prova o desfecho.
        return await Task.WhenAll(primeira, segunda);
    }

    private static async Task<Guid> ConcederAoMesmoTempoAsync(
        InicioSimultaneoDeTeste inicio, IServiceProvider servicos, string conta, (Guid perfil, EscopoDaConcessao escopo) concessao)
    {
        await inicio.AguardarOsOutrosAsync();
        return await ConcessoesDeTeste.ConcederAsync(servicos, conta, concessao.perfil, concessao.escopo);
    }

    private static async Task<Guid> ObterConcessaoAsync(IServiceProvider servicos, string conta, Guid perfil, Guid unidade)
    {
        await using AsyncServiceScope scope = servicos.CreateAsyncScope();
        UniPlusDbContext db = scope.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        return await db.Set<Concessao>()
            .Where(c => c.BeneficiarioEmissor == TestAuthHandler.DefaultIssuer
                && c.BeneficiarioContaId == conta
                && c.PerfilId == perfil
                && c.EscopoTipo == TipoDeEscopo.Unidade
                && c.UnidadeId == unidade
                && c.RevogadaEm == null)
            .Select(c => c.Id)
            .SingleAsync();
    }
}
