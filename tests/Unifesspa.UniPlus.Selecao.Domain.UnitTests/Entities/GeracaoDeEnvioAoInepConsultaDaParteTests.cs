namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class GeracaoDeEnvioAoInepConsultaDaParteTests
{
    [Fact]
    public void InscricaoIdsDaParte_EnvioComMilEUmaInscricoes_DevolveIdsOrdenadosPorParte()
    {
        Guid[] ids = [.. Enumerable.Range(1, 1001).Select(Id)];
        GeracaoDeEnvioAoInep geracao = CriarGeracao(1001);
        geracao.DividirEmPartes(ids);
        geracao.InscricaoIdsDaParte(1).Should().Equal(ids.Take(1000));
        geracao.InscricaoIdsDaParte(2).Should().Equal(ids.Skip(1000));
    }

    [Theory]
    [InlineData(3)]
    [InlineData(0)]
    [InlineData(-1)]
    public void InscricaoIdsDaParte_ParteInexistente_DevolveListaVazia(int numeroDaParte)
    {
        GeracaoDeEnvioAoInep geracao = CriarGeracao(1);
        geracao.DividirEmPartes([Id(1)]);
        geracao.InscricaoIdsDaParte(numeroDaParte).Should().BeEmpty();
    }

    [Fact]
    public void InscricaoIdsDaParte_EnvioNuncaDividido_DevolveListaVazia() =>
        CriarGeracao(1).InscricaoIdsDaParte(1).Should().BeEmpty();

    private static GeracaoDeEnvioAoInep CriarGeracao(int total) => GeracaoDeEnvioAoInep.Registrar(
        new EdicaoDoEnemDaEtapa(Id(1), Id(2), "2026"), "codigo", "v1", new string('a', 64),
        new AutoriaDoRegistro("conta-ficticia", null, DateTimeOffset.UnixEpoch), total);

    private static Guid Id(int valor) => Guid.Parse($"00000000-0000-0000-0000-{valor:x12}");
}
