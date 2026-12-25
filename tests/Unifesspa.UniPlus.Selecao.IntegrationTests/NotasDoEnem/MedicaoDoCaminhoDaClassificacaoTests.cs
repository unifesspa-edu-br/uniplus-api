namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using Microsoft.Extensions.DependencyInjection;

using Outbox.Cascading;

using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using Wolverine.Runtime;
using Wolverine.Transports;

using Xunit.Abstractions;

/// <summary>
/// O caminho inteiro, da confirmação da importação ao cálculo à mão, com a API e o PostgreSQL de verdade. Os tempos e a memória só são
/// informados: variam com a máquina e não reprovam o teste.
/// </summary>
[Trait("Category", "Integration")]
[Trait("Categoria", "Medicao")]
[Collection(ConsumidorDoCalculoColecao.Nome)]
public sealed class MedicaoDoCaminhoDaClassificacaoTests(CascadingFixture fixture, ITestOutputHelper saida) : IAsyncLifetime
{
    // O primeiro pedido de cada rota compila código: um percurso pequeno, sem informar nada, tira isso da medição. São dez turmas,
    // uma de cada perfil de modalidades.
    private const int InscricoesDoAquecimento = 400;

    private static readonly Uri FilaDoCalculo = new("postgresql://selecao_calculo_da_classificacao/");
    private readonly HostMedido _medido = HostMedido.Criar(fixture);

    // O host da fixture lê a configuração sem a fase do resultado: com o consumidor dele parado, quem consome é o host medido.
    public async Task InitializeAsync() => await ConsumidorDaFixture().StopAndDrainAsync();

    public async Task DisposeAsync()
    {
        await _medido.DisposeAsync();
        await ConsumidorDaFixture().StartAsync();
    }

    [MedicaoDoCalculoFact(DisplayName = "Medição do caminho completo da classificação com 5 mil inscrições")]
    public Task Medir_CincoMil() => MedirAsync(5_000);

    [MedicaoDoCalculoFact(DisplayName = "Medição do caminho completo da classificação com 20 mil inscrições")]
    public Task Medir_VinteMil() => MedirAsync(20_000);

    private async Task MedirAsync(int inscricoes)
    {
        await new PercursoMedido(fixture, _medido, InscricoesDoAquecimento, static _ => { }).PercorrerAsync();
        await new PercursoMedido(fixture, _medido, inscricoes, saida.WriteLine).PercorrerAsync();
    }

    private IListeningAgent ConsumidorDaFixture() =>
        fixture.Factory.Services.GetRequiredService<IWolverineRuntime>().Endpoints.FindListeningAgent(FilaDoCalculo)
            ?? throw new InvalidOperationException("O consumidor da fila do cálculo não foi encontrado.");
}
