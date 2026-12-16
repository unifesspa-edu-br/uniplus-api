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
public sealed class OfertaCursoReaderIdentificacoesAtuaisTests
{
    private readonly ConfiguracaoDbFixture _fixture;

    public OfertaCursoReaderIdentificacoesAtuaisTests(ConfiguracaoDbFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task ListarIdentificacoesAtuaisPorIdsAsync_OfertaVivaComCampus_DevolveIdentificacao()
    {
        (OfertaCurso oferta, Curso curso, Campus? campus) = await CadastrarAsync(comCampus: true);

        IReadOnlyList<IdentificacaoAtualDaOferta> resultado = await ListarAsync(oferta.Id);

        resultado.Should().ContainSingle().Which.Should().Be(
            new IdentificacaoAtualDaOferta(oferta.Id, curso.Id, curso.Codigo,
                new CampusDaOferta(campus!.Id, campus.Sigla, campus.Nome)));
    }

    [Fact]
    public async Task ListarIdentificacoesAtuaisPorIdsAsync_LocalSemCampus_DevolveCampusNulo()
    {
        (OfertaCurso oferta, _, _) = await CadastrarAsync(comCampus: false);

        IReadOnlyList<IdentificacaoAtualDaOferta> resultado = await ListarAsync(oferta.Id);

        resultado.Should().ContainSingle().Which.Campus.Should().BeNull();
    }

    [Fact]
    public async Task ListarIdentificacoesAtuaisPorIdsAsync_OfertaApagadaOuInexistente_NaoDevolveOferta()
    {
        (OfertaCurso oferta, _, _) = await CadastrarAsync(comCampus: false);
        await new ApoioDaPersistenciaDeOfertaCurso(_fixture).RemoverAsync(oferta.Id);

        IReadOnlyList<IdentificacaoAtualDaOferta> resultado = await ListarAsync(oferta.Id, Guid.NewGuid());

        resultado.Should().BeEmpty();
    }

    [Fact]
    public async Task ListarIdentificacoesAtuaisPorIdsAsync_ListaVazia_DevolveListaVazia()
    {
        await CadastrarAsync(comCampus: false);

        IReadOnlyList<IdentificacaoAtualDaOferta> resultado = await ListarAsync();

        resultado.Should().BeEmpty();
    }

    [Fact]
    public async Task ListarIdentificacoesAtuaisPorIdsAsync_IdsRepetidos_DevolveOfertaUmaVez()
    {
        (OfertaCurso oferta, _, _) = await CadastrarAsync(comCampus: false);

        IReadOnlyList<IdentificacaoAtualDaOferta> resultado = await ListarAsync(oferta.Id, oferta.Id);

        resultado.Should().ContainSingle().Which.OfertaId.Should().Be(oferta.Id);
    }

    private async Task<IReadOnlyList<IdentificacaoAtualDaOferta>> ListarAsync(params Guid[] ids)
    {
        await using UniPlusDbContext contexto = _fixture.CreateDbContext(userId: null);
        return await new OfertaCursoReader(contexto).ListarIdentificacoesAtuaisPorIdsAsync(ids);
    }

    private async Task<(OfertaCurso Oferta, Curso Curso, Campus? Campus)> CadastrarAsync(bool comCampus)
    {
        Curso curso = Curso.Criar(CodigoUnico(), "Engenharia Civil", "Bacharelado", "Graduação", null).ValorEsperado();
        Campus? campus = comCampus
            ? Campus.Criar($"C{Guid.NewGuid():N}"[..16], "Campus de Marabá", "1504208", "Marabá", "PA", null, null, null, null).ValorEsperado()
            : null;
        LocalOferta local = LocalOferta.Criar(
            new("CAMPUS_SEDE", campus?.Id, "1504208", "Marabá", "PA", null, null), Agora).ValorEsperado();
        OfertaCurso oferta = NovaOferta(curso.Id, local.Id, NovaUnidade());

        await GravarEntidadesAsync(curso, campus, local, oferta);
        return (oferta, curso, campus);
    }

    private async Task GravarEntidadesAsync(Curso curso, Campus? campus, LocalOferta local, OfertaCurso oferta)
    {
        await using UniPlusDbContext contexto = _fixture.CreateDbContext(AdminA);
        contexto.Cursos.Add(curso);
        if (campus is not null)
        {
            contexto.Campi.Add(campus);
        }

        contexto.LocaisOferta.Add(local);
        contexto.OfertasCurso.Add(oferta);
        await contexto.SaveChangesAsync();
    }
}
