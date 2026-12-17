namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.Assinantes;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Readers;
using Unifesspa.UniPlus.Configuracao.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.Infrastructure.Core.Authentication;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;

[Collection(ConfiguracaoDbCollection.Name)]
public sealed class OfertaDeAssinantesReaderTests(ConfiguracaoDbFixture fixture) : IAsyncLifetime
{
    private static readonly DateTimeOffset Instante = new(2026, 12, 15, 12, 0, 0, TimeSpan.Zero);

    public Task InitializeAsync() => RegistrosDeAssinanteDeTeste.ApagarTudoAsync(fixture.ConnectionString);

    public Task DisposeAsync() => RegistrosDeAssinanteDeTeste.ApagarTudoAsync(fixture.ConnectionString);

    [Fact]
    public async Task ListarAptosDasUnidades_CadastrosDiversos_FiltraEOrdena()
    {
        await using UniPlusDbContext contexto = fixture.CreateDbContext(userId: "admin-teste");
        Guid unidade = await GravarCadastrosAsync(contexto);
        IEmissorDasContas emissor = Substitute.For<IEmissorDasContas>();
        emissor.ObterAsync(Arg.Any<CancellationToken>()).Returns("emissor-teste");
        AssinanteReader reader = new(contexto, emissor);
        IReadOnlyList<AssinanteView> lidas = await reader.ListarAptosDasUnidadesAsync([unidade]);
        lidas.Select(static pessoa => pessoa.Codigo).Should().Equal("conta-ficticia-a", "conta-ficticia-b");
    }

    private static async Task<Guid> GravarCadastrosAsync(UniPlusDbContext contexto)
    {
        CadastroDeAssinanteRecord apta = Pessoa(21, "conta-ficticia-b", "Bia fictícia");
        CadastroDeAssinanteRecord outra = Pessoa(22, "conta-ficticia-a", "Ana fictícia");
        CadastroDeAssinanteRecord inativa = Pessoa(23, "conta-ficticia-c", "Cida fictícia");
        CadastroDeAssinanteRecord pendente = Pessoa(24, "conta-ficticia-d", "Dora fictícia");
        CadastroDeAssinanteRecord outroEmissor = Pessoa(25, "conta-ficticia-e", "Eva fictícia");
        outra.UnidadeId = inativa.UnidadeId = pendente.UnidadeId = outroEmissor.UnidadeId = apta.UnidadeId;
        inativa.Situacao = RegistrosDeAssinanteDeTeste.Inativa;
        pendente.RevisaoDoAceite++;
        outroEmissor.ContaEmissor = "outro-emissor";
        contexto.CadastroDeAssinantes.AddRange(apta, outra, inativa, pendente, outroEmissor);
        await contexto.SaveChangesAsync();
        return apta.UnidadeId;
    }

    private static CadastroDeAssinanteRecord Pessoa(byte indice, string codigo, string nome)
    {
        CadastroDeAssinanteRecord pessoa = RegistrosDeAssinanteDeTeste.ComAceite(indice, "emissor-teste", codigo, Instante);
        pessoa.Nome = nome;
        return pessoa;
    }
}
