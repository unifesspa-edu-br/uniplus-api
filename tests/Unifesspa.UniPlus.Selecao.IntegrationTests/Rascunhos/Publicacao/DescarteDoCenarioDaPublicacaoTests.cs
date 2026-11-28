namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos.Publicacao;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using Xunit;

/// <summary>
/// O host que o cenário da publicação cria para si para no descarte do cenário. Sem isso, cada teste deixaria um host vivo com
/// as próprias conexões abertas no banco compartilhado da coleção, até esgotar o limite de conexões do PostgreSQL.
/// </summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "OutboxCapability")]
public sealed class DescarteDoCenarioDaPublicacaoTests(CascadingFixture fixture)
{
    [Fact(DisplayName = "Ao descartar o cenário da publicação, o host que ele criou para")]
    public async Task Descartar_HostProprio_Para()
    {
        await using CenarioDaPublicacaoDoRascunho cenario = new(fixture);
        IHostApplicationLifetime ciclo = cenario.HostProprio!.Services.GetRequiredService<IHostApplicationLifetime>();

        await cenario.DisposeAsync();

        ciclo.ApplicationStopped.IsCancellationRequested.Should().BeTrue();
    }

    [Fact(DisplayName = "O fim de cada teste da publicação do rascunho descarta o cenário e para o host dele")]
    public Task FimDoTeste_Publicacao_ParaOHost() =>
        ConferirQueOFimDoTesteParaOHostAsync(new PublicacaoDoRascunhoEndpointTests(fixture), static classe => classe.Cenario);

    [Fact(DisplayName = "O fim de cada teste das recusas da publicação descarta o cenário e para o host dele")]
    public Task FimDoTeste_Recusas_ParaOHost() =>
        ConferirQueOFimDoTesteParaOHostAsync(new PublicacaoDoRascunhoRecusasEndpointTests(fixture), static classe => classe.Cenario);

    [Fact(DisplayName = "O fim de cada teste da conformidade e das recusas descarta o cenário e para o host dele")]
    public Task FimDoTeste_Conformidade_ParaOHost() =>
        ConferirQueOFimDoTesteParaOHostAsync(new ConformidadeERecusasDoRascunhoPeloEndpointTests(fixture), static classe => classe.Cenario);

    [Fact(DisplayName = "Com o cliente informado, o cenário não cria host próprio")]
    public async Task ClienteInformado_SemHostProprio()
    {
        await using CenarioDaPublicacaoDoRascunho cenario = new(fixture, new ClienteDoRascunhoDeTeste(fixture));

        cenario.HostProprio.Should().BeNull();
    }

    private static async Task ConferirQueOFimDoTesteParaOHostAsync<TClasse>(TClasse classe, Func<TClasse, CenarioDaPublicacaoDoRascunho> cenario)
        where TClasse : IAsyncLifetime, IAsyncDisposable
    {
        await using TClasse paraDescarte = classe;
        IHostApplicationLifetime ciclo = cenario(classe).HostProprio!.Services.GetRequiredService<IHostApplicationLifetime>();

        await ((IAsyncLifetime)classe).DisposeAsync();

        ciclo.ApplicationStopped.IsCancellationRequested.Should().BeTrue();
    }
}
