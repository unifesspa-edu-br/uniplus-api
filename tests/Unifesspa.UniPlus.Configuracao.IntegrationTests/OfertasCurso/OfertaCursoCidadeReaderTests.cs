namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.OfertasCurso;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Readers;
using Unifesspa.UniPlus.Configuracao.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Configuracao.IntegrationTests.OfertasCurso.ApoioDaPersistenciaDeOfertaCurso;

[Collection(ConfiguracaoDbCollection.Name)]
public sealed class OfertaCursoCidadeReaderTests(ConfiguracaoDbFixture fixture)
{
    [Fact]
    public async Task ObterPorIdAsync_OfertaComLocal_DevolveCidadeERegime()
    {
        (OfertaCurso maraba, _) = await SemearOfertasAsync();
        await using UniPlusDbContext ctx = fixture.CreateDbContext(userId: null);

        OfertaCursoView? oferta = await new OfertaCursoReader(ctx).ObterPorIdAsync(maraba.Id);

        oferta.Should().NotBeNull();
        oferta!.CidadeDoLocalDeOferta.Should().Be("Marabá");
        oferta.RegimeDeTurno.Should().Be("INTEGRAL");
    }

    [Fact]
    public async Task ListarVivasAsync_OfertasEmLocaisDiferentes_DevolveCidadeDeCadaLocal()
    {
        (OfertaCurso maraba, OfertaCurso xinguara) = await SemearOfertasAsync();
        await using UniPlusDbContext ctx = fixture.CreateDbContext(userId: null);
        var reader = new OfertaCursoReader(ctx);

        ConferirCidades(await reader.ListarVivasAsync(), maraba, xinguara);
        ConferirCidades(await reader.ListarVivasPorCodigosAsync([maraba.Codigo, xinguara.Codigo]), maraba, xinguara);
    }

    private static void ConferirCidades(IReadOnlyList<OfertaCursoView> ofertas, OfertaCurso maraba, OfertaCurso xinguara)
    {
        ofertas.Single(o => o.Id == maraba.Id).CidadeDoLocalDeOferta.Should().Be("Marabá");
        ofertas.Single(o => o.Id == xinguara.Id).CidadeDoLocalDeOferta.Should().Be("Xinguara");
    }

    private async Task<(OfertaCurso Maraba, OfertaCurso Xinguara)> SemearOfertasAsync()
    {
        var apoio = new ApoioDaPersistenciaDeOfertaCurso(fixture);
        (Guid cursoId, Guid localMaraba) = await apoio.SemearCursoELocalAsync();
        LocalOferta localXinguara = LocalOferta.Criar(new("CAMPUS_SEDE", null, "1508407", "Xinguara", "PA", null, null), Agora).ValorEsperado();
        OfertaCurso maraba = NovaOferta(cursoId, localMaraba, NovaUnidade());
        OfertaCurso xinguara = NovaOferta(cursoId, localXinguara.Id, NovaUnidade());
        await using UniPlusDbContext ctx = fixture.CreateDbContext(AdminA);
        ctx.LocaisOferta.Add(localXinguara);
        ctx.OfertasCurso.AddRange(maraba, xinguara);
        await ctx.SaveChangesAsync();
        return (maraba, xinguara);
    }
}
