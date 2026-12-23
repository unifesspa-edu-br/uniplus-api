namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.ApontamentosDaClassificacao;

using Npgsql;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.PareceresDaClassificacao;

/// <summary>
/// Um banco com um apontamento sobre o cálculo inteiro e outro sobre uma pessoa num curso, gravados uma vez para todos os testes da
/// classe, que só tentam operações recusadas.
/// </summary>
public sealed class ApontamentoGravadoDbFixture : IAsyncLifetime
{
    private readonly ProcessoSeletivoDbFixture _banco = new();

    public async Task InitializeAsync()
    {
        await _banco.InitializeAsync();
        await using CenarioDoParecerSobreOCalculo cenario = await CenarioDoParecerSobreOCalculo.CriarAsync(_banco.CreateDbContext);
        Guid[] pessoas = await cenario.InscreverAsync(6);
        CalculoDaClassificacao calculo = await cenario.CalcularAsync(pessoas);
        DateTimeOffset instante = CenarioDeDesignacaoParaAutorizacao.Inicio;
        await cenario.ApontarAsync(calculo, null, instante);
        await cenario.ApontarAsync(calculo, ApontamentoGravadoNoCenario.NoCurso(calculo, pessoas[0]), instante);
    }

    public Task DisposeAsync() => _banco.DisposeAsync();

    internal async Task<NpgsqlConnection> AbrirConexaoAsync()
    {
        NpgsqlConnection conexao = new(_banco.ConnectionString);
        await conexao.OpenAsync();
        return conexao;
    }
}
