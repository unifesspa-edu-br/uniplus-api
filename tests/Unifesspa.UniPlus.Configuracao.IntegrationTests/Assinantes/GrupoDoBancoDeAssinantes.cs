namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.Assinantes;

/// <summary>Compartilha o banco com cifra real entre as suítes do cadastro de assinantes.</summary>
[CollectionDefinition(Name)]
public sealed class GrupoDoBancoDeAssinantes : ICollectionFixture<BancoDeAssinantesComCifraReal>
{
    public const string Name = "assinantes-db";
}
