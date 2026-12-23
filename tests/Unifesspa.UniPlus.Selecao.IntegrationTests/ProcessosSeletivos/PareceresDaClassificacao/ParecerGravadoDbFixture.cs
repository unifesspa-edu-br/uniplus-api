namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.PareceresDaClassificacao;

using Npgsql;

using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>
/// Um banco com um parecer favorável e um desfavorável com texto e dois itens, este já substituído, gravados uma vez para todos os testes
/// da classe, que só tentam operações recusadas.
/// </summary>
public sealed class ParecerGravadoDbFixture : IAsyncLifetime
{
    private readonly ProcessoSeletivoDbFixture _banco = new();

    public async Task InitializeAsync()
    {
        await _banco.InitializeAsync();
        await using CenarioDoParecerSobreOCalculo cenario = await CenarioDoParecerSobreOCalculo.CriarAsync(_banco.CreateDbContext);
        Guid[] pessoas = await cenario.InscreverAsync(6);
        CalculoDaClassificacao calculo = await cenario.CalcularAsync(pessoas);
        DateTimeOffset instante = CenarioDeDesignacaoParaAutorizacao.Inicio;
        await cenario.DarParecerAsync(calculo, pessoas[0], instante);
        ParecerDaClassificacao primeiro = await cenario.DarParecerAsync(calculo, pessoas[CenarioDoParecerSobreOCalculo.Eliminada], instante, null, ["3.8", "9.2"], [1, 2, 3]);
        await cenario.DarParecerAsync(calculo, pessoas[CenarioDoParecerSobreOCalculo.Eliminada], instante.AddHours(1), primeiro.Id);
        await cenario.CalcularAsync(pessoas, ciclo: 2);
    }

    public Task DisposeAsync() => _banco.DisposeAsync();

    internal async Task<NpgsqlConnection> AbrirConexaoAsync()
    {
        NpgsqlConnection conexao = new(_banco.ConnectionString);
        await conexao.OpenAsync();
        return conexao;
    }
}
