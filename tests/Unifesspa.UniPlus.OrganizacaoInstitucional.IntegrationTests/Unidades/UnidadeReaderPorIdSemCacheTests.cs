namespace Unifesspa.UniPlus.OrganizacaoInstitucional.IntegrationTests.Unidades;

using AwesomeAssertions;

using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

using Unifesspa.UniPlus.Governance.Contracts;
using Unifesspa.UniPlus.Infrastructure.Core.Caching;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.OrganizacaoInstitucional.Domain.Entities;
using Unifesspa.UniPlus.OrganizacaoInstitucional.Infrastructure.Readers;
using Unifesspa.UniPlus.OrganizacaoInstitucional.IntegrationTests.Infrastructure;

/// <summary>
/// A leitura de uma Unidade viva pelo identificador, direto do banco e sem consultar o cache da lista: devolve a Unidade viva,
/// não devolve a excluída nem a que não existe.
/// </summary>
public sealed class UnidadeReaderPorIdSemCacheTests : IClassFixture<UnidadeDbFixture>
{
    private const string Usuario = "admin-leitura-por-id-sem-cache";

    private readonly UnidadeDbFixture _fixture;

    public UnidadeReaderPorIdSemCacheTests(UnidadeDbFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact(DisplayName = "ObterPorIdSemCacheAsync devolve a Unidade viva sem consultar o cache")]
    public async Task ObterPorIdSemCacheAsync_UnidadeViva_VoltaSemUsarOCache()
    {
        Unidade unidade = CadastroDeUnidadeDeTeste.ComNome("Unidade de leitura direta").Criar();
        await _fixture.GravarAsync(Usuario, unidade);
        await using UniPlusDbContext contexto = _fixture.CreateDbContext(userId: null);
        ICacheService cache = Substitute.For<ICacheService>();

        UnidadeView? lida = await Leitor(cache, contexto).ObterPorIdSemCacheAsync(unidade.Id, CancellationToken.None);

        lida.Should().NotBeNull();
        lida!.Nome.Should().Be(unidade.Nome);
        cache.ReceivedCalls().Should().BeEmpty();
    }

    [Fact(DisplayName = "ObterPorIdSemCacheAsync não devolve a Unidade excluída")]
    public async Task ObterPorIdSemCacheAsync_UnidadeExcluida_NaoVolta()
    {
        Unidade unidade = CadastroDeUnidadeDeTeste.ComNome("Unidade de leitura direta excluída").Criar();
        await _fixture.GravarAsync(Usuario, unidade);
        await _fixture.RemoverAsync<Unidade>(Usuario, unidade.Id);
        await using UniPlusDbContext contexto = _fixture.CreateDbContext(userId: null);

        UnidadeView? lida = await Leitor(Substitute.For<ICacheService>(), contexto).ObterPorIdSemCacheAsync(unidade.Id, CancellationToken.None);

        lida.Should().BeNull();
    }

    [Fact(DisplayName = "ObterPorIdSemCacheAsync não devolve Unidade para identificador que não existe")]
    public async Task ObterPorIdSemCacheAsync_IdentificadorInexistente_NaoVolta()
    {
        await using UniPlusDbContext contexto = _fixture.CreateDbContext(userId: null);

        UnidadeView? lida = await Leitor(Substitute.For<ICacheService>(), contexto).ObterPorIdSemCacheAsync(Guid.NewGuid(), CancellationToken.None);

        lida.Should().BeNull();
    }

    private static UnidadeReader Leitor(ICacheService cache, UniPlusDbContext contexto) =>
        new(cache, contexto, NullLogger<UnidadeReader>.Instance);
}
