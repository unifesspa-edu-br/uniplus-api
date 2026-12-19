namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Migrations.AtualizacaoDosProcessosPublicados;

using System.Globalization;

using AwesomeAssertions;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Monolito.TestSupport.Migracoes;

internal sealed class ApoioDaAtualizacaoDosProcessos : IDisposable
{
    internal BancoParadoNaMigrationAnterior Banco { get; } = new("UnificaIdentidadeDasBancas", UniPlusDbContext.EsquemaDaPlataforma);

    internal async Task InitializeAsync()
    {
        await Banco.InitializeAsync(false);
        await Banco.MigrarParaAnteriorAsync();
    }

    internal Task DisposeAsync() => Banco.DisposeAsync();
    public void Dispose() => Banco.Dispose();

    internal async Task<(HostDaAtualizacao Host, HttpClient Cliente, string[] Processos)> PrepararProcessosAsync()
    {
        await RetratoRestaurado.RestaurarAsync(Banco, await RetratoRestaurado.LerAsync());
        string[] processos = await Banco.LerStringsAsync("SELECT id::text FROM selecao.processos_seletivos ORDER BY id");
        processos.Should().HaveCount(2);
        HostDaAtualizacao host = new();
        await host.IniciarAsync(Banco.ConnectionString);
        return (host, host.CriarCliente(), processos);
    }

    internal async Task<int> ContarVersoesAsync(Guid processo) =>
        int.Parse((await Banco.LerStringsAsync($"SELECT count(*)::text FROM selecao.versoes_configuracao WHERE processo_seletivo_id = '{processo}'"))[0], CultureInfo.InvariantCulture);
}
