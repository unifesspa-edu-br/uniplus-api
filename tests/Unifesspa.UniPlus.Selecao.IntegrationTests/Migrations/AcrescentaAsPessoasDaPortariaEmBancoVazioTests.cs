namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Migrations;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Monolito.TestSupport.Migracoes;

public sealed class AcrescentaAsPessoasDaPortariaEmBancoVazioTests : IAsyncLifetime, IDisposable
{
    private readonly BancoParadoNaMigrationAnterior _banco = new("AcrescentaAsPessoasDaPortariaDasBancas");

    public Task InitializeAsync() => _banco.InitializeAsync();
    public Task DisposeAsync() => _banco.DisposeAsync();
    public void Dispose() => _banco.Dispose();

    [Fact]
    public async Task Migrar_SemDadosDeNegocio_AplicaECriaOEsquema()
    {
        await ConferirEstadoAnteriorAsync();

        await _banco.Migrador.MigrateAsync(_banco.Atual);

        (await _banco.Contexto.Database.GetAppliedMigrationsAsync()).Should().EndWith(_banco.Atual);
        (await _banco.ContarAsync(TabelasNovas)).Should().Be(2);
        (await _banco.ContarAsync(ColunasNovas)).Should().Be(2);
        (await _banco.ContarAsync(ColunaAnterior)).Should().Be(0);
    }

    private async Task ConferirEstadoAnteriorAsync()
    {
        _banco.Atual.Should().Be("20261230212312_AcrescentaAsPessoasDaPortariaDasBancas");
        (await _banco.Contexto.Database.GetAppliedMigrationsAsync()).Should().EndWith(_banco.Anterior).And.NotContain(_banco.Atual);
        (await _banco.ContarAsync("SELECT count(*) FROM selecao.termos_assinados_da_banca")).Should().Be(0);
        (await _banco.ContarAsync("SELECT count(*) FROM selecao.designacoes_na_banca")).Should().Be(0);
        (await _banco.ContarAsync("SELECT count(*) FROM selecao.portarias_de_designacao")).Should().Be(0);
        (await _banco.ContarAsync(TabelasNovas)).Should().Be(0);
        (await _banco.ContarAsync(ColunaAnterior)).Should().Be(1);
    }

    private const string TabelasNovas = """
        SELECT count(*) FROM information_schema.tables WHERE table_schema = 'selecao'
          AND table_name IN ('pessoas_da_portaria', 'analises_da_portaria')
        """;

    private const string ColunasNovas = """
        SELECT count(*) FROM information_schema.columns WHERE table_schema = 'selecao'
          AND ((table_name = 'portarias_de_designacao' AND column_name = 'data_da_portaria')
            OR (table_name = 'termos_assinados_da_banca' AND column_name = 'portaria_id'))
        """;

    private const string ColunaAnterior = """
        SELECT count(*) FROM information_schema.columns WHERE table_schema = 'selecao'
          AND table_name = 'termos_assinados_da_banca' AND column_name = 'designacao_id'
        """;
}
