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
}
