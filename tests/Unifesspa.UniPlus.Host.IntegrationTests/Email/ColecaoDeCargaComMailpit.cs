namespace Unifesspa.UniPlus.Host.IntegrationTests.Email;

[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class ColecaoDeCargaComMailpit : ICollectionFixture<MonolitoComMailpitFixture>
{
    public const string Name = "Monólito com Mailpit para carga";
}
