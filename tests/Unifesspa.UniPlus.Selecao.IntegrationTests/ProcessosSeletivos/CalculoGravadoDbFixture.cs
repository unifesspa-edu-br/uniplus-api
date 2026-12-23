namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using Npgsql;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;

/// <summary>Um banco com um só cálculo concluído, gravado uma vez para todos os testes da classe, que só tentam operações recusadas.</summary>
public sealed class CalculoGravadoDbFixture : IAsyncLifetime
{
    private readonly ProcessoSeletivoDbFixture _banco = new();

    public async Task InitializeAsync()
    {
        await _banco.InitializeAsync();
        CenarioDoCalculoDaClassificacao cenario = await CenarioDoCalculoDaClassificacao.CriarAsync(_banco);
        await using UniPlusDbContext contexto = _banco.CreateDbContext();
        await cenario.GravarConcluidoAsync(contexto);
    }

    public Task DisposeAsync() => _banco.DisposeAsync();

    internal async Task<NpgsqlConnection> AbrirConexaoAsync()
    {
        NpgsqlConnection conexao = new(_banco.ConnectionString);
        await conexao.OpenAsync();
        return conexao;
    }
}
