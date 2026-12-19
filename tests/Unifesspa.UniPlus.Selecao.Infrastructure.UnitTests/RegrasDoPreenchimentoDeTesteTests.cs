namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Seed;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class RegrasDoPreenchimentoDeTesteTests
{
    [Fact]
    public void Federais_ComparadasComSemente_PreservamTipoEDeclaracao()
    {
        RegrasDoPreenchimentoDeTeste.Federais.Should().HaveCount(SementeDasRegrasDoPreenchimentoDasVagas.Itens.Count);
        foreach (RegraCatalogoSeedItem item in SementeDasRegrasDoPreenchimentoDasVagas.Itens)
        {
            (string Codigo, Domain.Enums.TipoRegra Tipo, string Declaracao) copia = RegrasDoPreenchimentoDeTeste.Federais.Single(regra => regra.Codigo == item.Codigo);
            copia.Tipo.Should().Be(item.Tipo);
            copia.Declaracao.Should().Be(item.DeclaracaoDaRegraJson);
        }
    }
}
