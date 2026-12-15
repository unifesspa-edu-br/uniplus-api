namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Email;

using AwesomeAssertions;

using Unifesspa.UniPlus.Infrastructure.Core.Email;

public sealed class RepositorioDosPedidosDeEmailTests
{
    [Theory]
    [InlineData(RepositorioDosPedidosDeEmail.SqlMarcarIncertoSeReservaVencida)]
    [InlineData(RepositorioDosPedidosDeEmail.SqlMarcarReservasVencidasComoIncerto)]
    public void ConsultasDeReserva_NoInstanteDoVencimento_UsamOCorteEstrito(string sql) =>
        sql.Should().Contain("reservado_ate < @agora");

    [Theory]
    [InlineData(RepositorioDosPedidosDeEmail.SqlMarcarFalhoSeVencido)]
    [InlineData(RepositorioDosPedidosDeEmail.SqlExpirarPendentes)]
    public void ConsultasDeExpiracao_NoInstanteDoLimite_ExcluemOPedido(string sql) =>
        sql.Should().Contain("criado_em < @limite");

    [Theory]
    [InlineData(RepositorioDosPedidosDeEmail.SqlMarcarIncertoSeReservaVencida, RepositorioDosPedidosDeEmail.SqlMarcarReservasVencidasComoIncerto)]
    [InlineData(RepositorioDosPedidosDeEmail.SqlMarcarFalhoSeVencido, RepositorioDosPedidosDeEmail.SqlExpirarPendentes)]
    public void ConsultasIndividuaisEEmLote_ParaAMesmaAcao_UsamOMesmoSet(string individual, string lote)
    {
        ArgumentNullException.ThrowIfNull(individual);
        ArgumentNullException.ThrowIfNull(lote);
        string setIndividual = individual.Split(" SET ")[1].Split(" WHERE ")[0];
        string setEmLote = lote.Split(" SET ")[1].Split(" WHERE ")[0];
        setIndividual.Should().Be(setEmLote);
    }
}
