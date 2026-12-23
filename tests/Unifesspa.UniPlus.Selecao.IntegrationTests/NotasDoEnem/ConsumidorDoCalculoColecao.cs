namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

// Para as classes que esperam o host do próprio teste consumir a mensagem do cálculo. A coleção própria dá a elas banco e fila
// próprios: assim nenhum host criado por outra classe consome a mensagem no lugar dele.
[CollectionDefinition(Nome, DisableParallelization = true)]
public sealed class ConsumidorDoCalculoColecao : ICollectionFixture<CascadingFixture>
{
    public const string Nome = "consumidor-do-calculo";
}
