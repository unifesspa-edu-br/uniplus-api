namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.Migracoes;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Services;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Monolito.TestSupport.Migracoes;

public sealed class AcrescentaTrabalhadorDoLarNasFontesDeRendaTests : IAsyncLifetime, IDisposable
{
    private static readonly Guid DadoId = Guid.Parse("fa700000-0000-7000-8000-000000000069");
    private readonly BancoParadoNaMigrationAnterior _banco = new("AcrescentaTrabalhadorDoLarNasFontesDeRenda");

    public Task InitializeAsync() => _banco.InitializeAsync();
    public Task DisposeAsync() => _banco.DisposeAsync();
    public void Dispose() => _banco.Dispose();

    [Fact]
    public async Task Migrar_ComOnzeOpcoes_AcrescentaTrabalhadorDoLarEPreservaAsAnteriores()
    {
        List<Opcao> anteriores = await LerAsync();
        anteriores.Should().HaveCount(11);
        await _banco.Migrador.MigrateAsync(_banco.Atual);
        List<Opcao> opcoes = await LerAsync();
        opcoes.Should().HaveCount(12);
        opcoes.Take(11).Should().Equal(anteriores);
        opcoes[11].Should().Be(new Opcao(Guid.Parse("fa70d000-0000-7000-8000-000000000158"),
            "TRABALHADOR_DO_LAR", "Trabalhador(a) do lar", 11, true));
    }

    [Fact]
    public async Task Migrar_ComTrabalhadorDoLarExistente_PreservaALinhaSemDuplicar()
    {
        await InserirExistenteAsync();
        List<Opcao> anteriores = await LerAsync();
        anteriores.Should().HaveCount(12);
        await _banco.Migrador.MigrateAsync(_banco.Atual);
        List<Opcao> opcoes = await LerAsync();
        opcoes.Should().HaveCount(12).And.Equal(anteriores);
        opcoes.Count(o => o.Codigo == "TRABALHADOR_DO_LAR").Should().Be(1);
    }

    [Fact]
    public async Task Migrar_AposVoltarAMigrationAnterior_PreservaTodasAsOpcoes()
    {
        await _banco.Migrador.MigrateAsync(_banco.Atual);
        List<Opcao> anteriores = await LerAsync();
        await _banco.Migrador.MigrateAsync(_banco.Anterior);
        (await LerAsync()).Should().Equal(anteriores);
        await _banco.Migrador.MigrateAsync(_banco.Atual);
        (await LerAsync()).Should().Equal(anteriores);
    }

    [Fact]
    public async Task Catalogo_CategoriasDeRendaDaFamilia_HerdaTrabalhadorDoLarSemValoresProprios()
    {
        await _banco.Migrador.MigrateAsync(_banco.Atual);
        DadoCandidato membro = await _banco.Contexto.Set<DadoCandidato>().AsNoTracking()
            .Include(d => d.ValoresDominioDeclarados).SingleAsync(d => d.Id == DadoId);
        DadoCandidato agregado = CriarAgregado(membro);
        VocabularioDoCatalogo.ParaRegras([membro, agregado])["CATEGORIAS_RENDA_FAMILIA"].Valores
            .Select(v => v.Codigo).Should().Contain("TRABALHADOR_DO_LAR");
        agregado.ValoresDominioDeclarados.Should().BeEmpty();
    }

    private static DadoCandidato CriarAgregado(DadoCandidato membro) => CriacaoDoDado.CriarAgregadoDoAdministrador(
        new DescritivoDoDado("CATEGORIAS_RENDA_FAMILIA", "Categorias de renda presentes na família", "Categorias de renda da família."),
        membro.Codigo, new CatalogoDeDados([membro], []),
        new DefinicaoDoDado(null, null, null, null, "HABILITACAO", null, ClassificacaoDeProtecao.Pessoal,
            "Comprovação da renda familiar.", HipoteseLegalTratamento.CumprimentoObrigacaoLegal)).Value!;

    private Task<int> InserirExistenteAsync() => _banco.Contexto.Database.ExecuteSqlInterpolatedAsync($"""
        INSERT INTO configuracao.opcoes_dos_dados (id, dado_do_candidato_id, codigo, descricao, ordem, ativo, created_at)
        VALUES ({Guid.NewGuid()}, {DadoId}, 'TRABALHADOR_DO_LAR', 'Descrição existente', 11, false, '2026-01-01 00:00:00+00')
        """);

    private async Task<List<Opcao>> LerAsync() => await _banco.Contexto.Set<DadoValorDominio>().AsNoTracking()
        .Where(v => v.DadoCandidatoId == DadoId).OrderBy(v => v.Ordem)
        .Select(v => new Opcao(v.Id, v.Codigo, v.Descricao, v.Ordem, v.Ativo)).ToListAsync();

    private sealed record Opcao(Guid Id, string Codigo, string? Descricao, int Ordem, bool Ativo);
}
