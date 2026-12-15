namespace Unifesspa.UniPlus.Host.IntegrationTests.Email;

using AwesomeAssertions;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

using Npgsql;

using Unifesspa.UniPlus.Infrastructure.Core.Email;

[Collection(MonolitoComMailpitCollection.Name)]
public sealed class VencimentoDosPedidosDeEmailNoBancoTests(MonolitoComMailpitFixture fixture)
{
    private static readonly DateTimeOffset Limite = new(2000, 1, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan UmMicrossegundo = TimeSpan.FromTicks(10);
    private static readonly TimeSpan Prazo = TimeSpan.FromHours(2);
    private const string Finalidade = "instalacao.codigo";
    private string Conexao => fixture.Factory.Services.GetRequiredService<IConfiguration>().GetConnectionString("UniPlusDb")!;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Expiracao_NoLimiteEDepois_VenceSomenteDepois(bool emLote)
    {
        FakeTimeProvider relogio = new(Limite + TimeSpan.FromHours(2));
        RepositorioDosPedidosDeEmail repositorio = CriarRepositorio(relogio);
        Guid id = await InserirAsync(reservado: false);
        try { await ConferirExpiracaoAsync(repositorio, relogio, id, emLote); }
        finally { await ExcluirAsync(id); }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Reserva_NoLimiteEDepois_VenceSomenteDepois(bool emLote)
    {
        FakeTimeProvider relogio = new(Limite);
        RepositorioDosPedidosDeEmail repositorio = CriarRepositorio(relogio);
        Guid id = await InserirAsync(reservado: true);
        try { await ConferirReservaAsync(repositorio, relogio, id, emLote); }
        finally { await ExcluirAsync(id); }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Reservar_NoLimiteEDepois_SomenteNoLimite(bool depois)
    {
        FakeTimeProvider relogio = new(Limite + Prazo + (depois ? UmMicrossegundo : TimeSpan.Zero));
        RepositorioDosPedidosDeEmail repositorio = CriarRepositorio(relogio);
        Guid id = await InserirAsync(reservado: false);
        try { (await repositorio.ReservarAsync(id, Finalidade, Prazo, default)).HasValue.Should().Be(!depois); }
        finally { await ExcluirAsync(id); }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task LerConteudo_NoLimiteDaReservaEDepois_SomenteNoLimite(bool depois)
    {
        FakeTimeProvider relogio = new(Limite + (depois ? UmMicrossegundo : TimeSpan.Zero));
        RepositorioDosPedidosDeEmail repositorio = CriarRepositorio(relogio);
        Guid id = await InserirParaValidadeAsync(prazoNoLimite: false);
        try { (await repositorio.LerConteudoAsync(id, Finalidade, 1, default) is not null).Should().Be(!depois); }
        finally { await ExcluirAsync(id); }
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task RegistrarInicio_NoLimiteEDepois_SomenteNoLimite(bool prazoNoLimite, bool depois)
    {
        FakeTimeProvider relogio = new(Limite + (depois ? UmMicrossegundo : TimeSpan.Zero));
        RepositorioDosPedidosDeEmail repositorio = CriarRepositorio(relogio);
        Guid id = await InserirParaValidadeAsync(prazoNoLimite);
        try { (await repositorio.RegistrarInicioDoEnvioAsync(id, Finalidade, 1, Prazo, default)).Should().Be(!depois); }
        finally { await ExcluirAsync(id); }
    }

    private static async Task ConferirExpiracaoAsync(RepositorioDosPedidosDeEmail repositorio, FakeTimeProvider relogio, Guid id, bool emLote)
    {
        await ExpirarAsync(repositorio, relogio, id, emLote);
        (await repositorio.LerMetadadosAsync(id, default))!.Situacao.Should().Be(SituacaoDoPedidoDeEmail.Pendente);
        relogio.Advance(UmMicrossegundo);
        await ExpirarAsync(repositorio, relogio, id, emLote);
        (await repositorio.LerMetadadosAsync(id, default))!.Situacao.Should().Be(SituacaoDoPedidoDeEmail.Falho);
    }

    private static async Task ConferirReservaAsync(RepositorioDosPedidosDeEmail repositorio, FakeTimeProvider relogio, Guid id, bool emLote)
    {
        await VencerReservaAsync(repositorio, relogio, id, emLote);
        MetadadosDoPedidoDeEmail antes = (await repositorio.LerMetadadosAsync(id, default))!;
        antes.Situacao.Should().Be(SituacaoDoPedidoDeEmail.Pendente);
        antes.ReservadoAte.Should().Be(Limite);
        relogio.Advance(UmMicrossegundo);
        await VencerReservaAsync(repositorio, relogio, id, emLote);
        MetadadosDoPedidoDeEmail depois = (await repositorio.LerMetadadosAsync(id, default))!;
        depois.Situacao.Should().Be(SituacaoDoPedidoDeEmail.AceiteIncerto);
        depois.ReservadoAte.Should().BeNull();
    }

    private static async Task ExpirarAsync(RepositorioDosPedidosDeEmail repositorio, FakeTimeProvider relogio, Guid id, bool emLote)
    {
        DateTimeOffset agora = relogio.GetUtcNow();
        DateTimeOffset limite = agora - TimeSpan.FromHours(2);
        if (emLote) await repositorio.ExpirarPendentesAsync(limite, agora, default);
        else await repositorio.MarcarFalhoSeVencidoAsync(id, limite, default);
    }

    private static async Task VencerReservaAsync(RepositorioDosPedidosDeEmail repositorio, FakeTimeProvider relogio, Guid id, bool emLote)
    {
        if (emLote) await repositorio.MarcarReservasVencidasComoIncertoAsync(relogio.GetUtcNow(), default);
        else await repositorio.MarcarIncertoSeReservaVencidaAsync(id, default);
    }

    private RepositorioDosPedidosDeEmail CriarRepositorio(TimeProvider relogio) =>
        new(Conexao, Options.Create(new EmailSmtpOptions()), relogio);

    private async Task<Guid> InserirParaValidadeAsync(bool prazoNoLimite)
    {
        Guid id = await InserirAsync(reservado: false);
        await using NpgsqlConnection db = new(Conexao);
        await db.OpenAsync();
        const string sql = "UPDATE plataforma.pedidos_de_email SET criado_em = @criado, reservado_ate = @reserva, conteudo_cifrado = @conteudo WHERE id = @id";
        await using NpgsqlCommand cmd = new(sql, db);
        cmd.Parameters.AddWithValue("id", id);
        cmd.Parameters.AddWithValue("criado", Limite - (prazoNoLimite ? Prazo : TimeSpan.FromMinutes(1)));
        cmd.Parameters.AddWithValue("reserva", Limite + (prazoNoLimite ? TimeSpan.FromHours(1) : TimeSpan.Zero));
        cmd.Parameters.AddWithValue("conteudo", new byte[] { 1 });
        await cmd.ExecuteNonQueryAsync();
        return id;
    }

    private async Task<Guid> InserirAsync(bool reservado)
    {
        Guid id = Guid.NewGuid();
        await using NpgsqlConnection db = new(Conexao);
        await db.OpenAsync();
        const string sql = "INSERT INTO plataforma.pedidos_de_email (id, finalidade, situacao, criado_em, atualizado_em, reservado_ate, envio_iniciado_em, tentativas) VALUES (@id, 'instalacao.codigo', 0, @criado, @criado, @reserva, @inicio, 1)";
        await using NpgsqlCommand cmd = new(sql, db);
        cmd.Parameters.AddWithValue("id", id);
        cmd.Parameters.AddWithValue("criado", reservado ? Limite - TimeSpan.FromMinutes(1) : Limite);
        cmd.Parameters.AddWithValue("reserva", NpgsqlTypes.NpgsqlDbType.TimestampTz, reservado ? Limite : DBNull.Value);
        cmd.Parameters.AddWithValue("inicio", NpgsqlTypes.NpgsqlDbType.TimestampTz, reservado ? Limite - TimeSpan.FromSeconds(1) : DBNull.Value);
        await cmd.ExecuteNonQueryAsync();
        return id;
    }

    private async Task ExcluirAsync(Guid id)
    {
        await using NpgsqlConnection db = new(Conexao);
        await db.OpenAsync();
        await using NpgsqlCommand cmd = new("DELETE FROM plataforma.pedidos_de_email WHERE id = @id", db);
        cmd.Parameters.AddWithValue("id", id);
        await cmd.ExecuteNonQueryAsync();
    }
}
