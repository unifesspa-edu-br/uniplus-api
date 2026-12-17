namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.Assinantes;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Readers;
using Unifesspa.UniPlus.Configuracao.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.Infrastructure.Core.Authentication;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;

[Collection(ConfiguracaoDbCollection.Name)]
public sealed class EmissorDasContasNoAssinanteReaderTests(ConfiguracaoDbFixture fixture) : IAsyncLifetime
{
    private const string Authority = "http://interno:8080/realms/teste";
    private const string Emissor = "https://emissor.exemplo/realms/teste";
    private static readonly DateTimeOffset Instante = new(2026, 12, 15, 12, 0, 0, TimeSpan.Zero);

    public Task InitializeAsync() => RegistrosDeAssinanteDeTeste.ApagarTudoAsync(fixture.ConnectionString);

    public Task DisposeAsync() => RegistrosDeAssinanteDeTeste.ApagarTudoAsync(fixture.ConnectionString);

    [Fact]
    public async Task Consultas_AuthorityDiferenteDoEmissor_EncontramSomenteContaDoEmissor()
    {
        await using UniPlusDbContext contexto = fixture.CreateDbContext(userId: "admin-teste");
        CadastroDeAssinanteRecord aceita = RegistrosDeAssinanteDeTeste.ComAceite(41, Emissor, "conta-ficticia-aceita", Instante);
        CadastroDeAssinanteRecord outra = RegistrosDeAssinanteDeTeste.ComAceite(42, Authority, "conta-ficticia-outra", Instante);
        outra.UnidadeId = aceita.UnidadeId;
        contexto.CadastroDeAssinantes.AddRange(aceita, outra);
        await contexto.SaveChangesAsync();
        using ServiceProvider servicos = CriarServicos(contexto);
        AssinanteReader leitor = servicos.GetRequiredService<AssinanteReader>();
        IReadOnlyList<AssinanteView> porCodigos = await leitor.ListarPorCodigosAsync(["conta-ficticia-aceita", "conta-ficticia-outra"]);
        IReadOnlyList<AssinanteView> aptos = await leitor.ListarAptosDasUnidadesAsync([aceita.UnidadeId]);
        porCodigos.Select(pessoa => pessoa.Codigo).Should().Equal("conta-ficticia-aceita");
        aptos.Select(pessoa => pessoa.Codigo).Should().Equal("conta-ficticia-aceita");
    }

    private static ServiceProvider CriarServicos(UniPlusDbContext contexto)
    {
        IEmissorDasContas emissor = Substitute.For<IEmissorDasContas>();
        emissor.ObterAsync(Arg.Any<CancellationToken>()).Returns(Emissor);
        ServiceCollection servicos = new();
        servicos.AddSingleton(Microsoft.Extensions.Options.Options.Create(new AuthOptions
        {
            Authority = Authority,
            Audience = "publico-teste",
            ClientId = "aplicacao-teste",
        }));
        servicos.AddSingleton(contexto);
        servicos.AddSingleton(emissor);
        servicos.AddTransient<AssinanteReader>();
        return servicos.BuildServiceProvider();
    }
}
