namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ApuracaoDaHomologacao;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

internal static class SubstituicaoDaConsultaDeTeste
{
    internal static async Task<(string Titular, string Substituto)> PrepararAsync(
        CascadingFixture fixture, CenarioDaConsultaComPostgres cenario)
    {
        string titular = await AcessoDaConsultaDeTeste.ConcederAsync(fixture, cenario.Processo.ProcessoId, designar: false);
        string substituto = await AcessoDaConsultaDeTeste.ConcederAsync(fixture, cenario.Processo.ProcessoId, designar: false);
        DesignacaoNaBanca designacaoTitular = await DesignarAsync(fixture, cenario, titular, TitularidadeNaBanca.Titular);
        DesignacaoNaBanca designacaoSubstituta = await DesignarAsync(fixture, cenario, substituto, TitularidadeNaBanca.Suplente);
        await GravarAsync(fixture, designacaoTitular, designacaoSubstituta);
        return (titular, substituto);
    }

    private static Task<DesignacaoNaBanca> DesignarAsync(CascadingFixture fixture, CenarioDaConsultaComPostgres cenario,
        string pessoa, TitularidadeNaBanca titularidade) =>
        ProcessoDoEnemPublicadoDeTeste.DesignarAsync(fixture, (cenario.Processo.ProcessoId, cenario.Ato),
            new PessoaDaBanca(TestAuthHandler.DefaultIssuer, pessoa), FuncaoNaBanca.Integrante, titularidade);

    private static async Task GravarAsync(CascadingFixture fixture, DesignacaoNaBanca titular, DesignacaoNaBanca substituta)
    {
        DateTimeOffset agora = DateTimeOffset.UtcNow;
        SubstituicaoNaBanca substituicao = SubstituicaoNaBanca.Criar(titular.BancaId, titular.Id, substituta.Id,
            PeriodoDaSubstituicao.Criar(agora.AddDays(-1), agora.AddDays(1)), titular.Pessoa,
            TextoSensivelCifrado.Reidratar([1, 2, 3]), agora);
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext contexto = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        contexto.Add(substituicao);
        await contexto.SaveChangesAsync();
    }
}
