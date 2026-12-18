namespace Unifesspa.UniPlus.Host.IntegrationTests.Email;

using System.Text;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Npgsql;

using Unifesspa.UniPlus.Application.Abstractions.Email;
using Unifesspa.UniPlus.Infrastructure.Core.Email;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;

using Wolverine;
using Wolverine.Runtime;
using Wolverine.Runtime.Serialization;

[Collection(MonolitoComMailpitCollection.Name)]
public sealed class ConversaoDoPedidoAntigoDeEmailNoHostTests(MonolitoComMailpitFixture fixture)
{
    private readonly Guid _id = Guid.NewGuid();
    private readonly string _assunto = $"Confirmação {Guid.NewGuid():N}";
    private readonly string _endereco = $"helena.{Guid.NewGuid():N}@example.org";
    private readonly string _texto = $"Código 12345678 {Guid.NewGuid():N}";
    private readonly List<Guid> _entregas = [];

    [Fact]
    public async Task Converter_PrimeiraEntrega_EnviaUmaVezEApagaConteudo()
    {
        await InserirAsync(0);
        await AguardarAsync(() => ContarPedidoAsync(1, false));
        (await PedidosDeEmailDeTeste.ContarMensagensAsync(fixture.ApiDoMailpit, _assunto)).Should().Be(1);
        await ConferirMortasAsync();
        await ConferirTabelasAsync();
    }

    [Fact]
    public async Task Converter_MesmoPedidoDuasVezes_EnviaUmaVezECriaUmPedido()
    {
        await InserirAsync(0);
        await InserirAsync(0);
        await AguardarConsumoAsync();
        await AguardarAsync(() => ContarPedidoAsync(1, false));
        await AguardarFilaVaziaAsync();
        (await PedidosDeEmailDeTeste.ContarMensagensAsync(fixture.ApiDoMailpit, _assunto)).Should().Be(1);
        (await ContarPedidoAsync(1, false)).Should().Be(1);
        await ConferirMortasAsync();
    }

    [Fact]
    public async Task Converter_TentativaAnterior_PreservaConteudoSemEnviar()
    {
        await InserirAsync(1);
        await AguardarAsync(() => ContarPedidoAsync(3, true));
        await AguardarFilaVaziaAsync();
        (await PedidosDeEmailDeTeste.ContarMensagensAsync(fixture.ApiDoMailpit, _assunto)).Should().Be(0);
        await ConferirMortasAsync();
        await ConferirAusenciaDeEntregaAsync();
    }

    [Fact]
    public async Task Converter_TentativaAnteriorAgendada_PreservaConteudoSemEnviar()
    {
        await InserirAsync(1, agendada: true);
        await AguardarAsync(() => ContarPedidoAsync(3, true));
        await AguardarFilaVaziaAsync();
        (await PedidosDeEmailDeTeste.ContarMensagensAsync(fixture.ApiDoMailpit, _assunto)).Should().Be(0);
        await ConferirMortasAsync();
        await ConferirAusenciaDeEntregaAsync();
    }

    [Fact]
    public async Task Limpar_PedidoNascidoIncerto_ApagaConteudoAposRetencao()
    {
        await InserirAsync(1);
        await AguardarAsync(() => ContarPedidoAsync(3, true));
        await EnvelhecerIncertoAsync();
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        LimpezaDosPedidosDeEmail limpeza = ActivatorUtilities.CreateInstance<LimpezaDosPedidosDeEmail>(escopo.ServiceProvider);
        await limpeza.ExecutarAsync(default);
        (await ContarIncertoLimpoAsync()).Should().Be(1);
    }

    private async Task EnvelhecerIncertoAsync()
    {
        await using NpgsqlConnection banco = new(fixture.ConnectionString);
        await banco.OpenAsync();
        await using NpgsqlCommand comando = new("UPDATE plataforma.pedidos_de_email SET incerto_em = clock_timestamp() - interval '73 hours' WHERE id = @id", banco);
        comando.Parameters.AddWithValue("id", _id);
        await comando.ExecuteNonQueryAsync();
    }

    [Theory]
    [InlineData("finalidade.inexistente")]
    [InlineData("pessoa@example.org")]
    public async Task Converter_FinalidadeDesconhecida_DescartaSemPedido(string finalidade)
    {
        await InserirAsync(0, finalidade);
        await AguardarConsumoAsync(permitirAusentes: true);
        await AguardarFilaVaziaAsync();
        (await ContarPedidosAsync()).Should().Be(0);
        (await PedidosDeEmailDeTeste.ContarMensagensAsync(fixture.ApiDoMailpit, _assunto)).Should().Be(0);
        await ConferirMortasAsync();
    }

    [Fact]
    public async Task Publicar_MensagemAntiga_SemRotaNaoGravaMensagem()
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        EnviarEmail email = new(_id, _endereco, _assunto, _texto, $"<p>{_texto}</p>", "instalacao.codigo");
        escopo.ServiceProvider.GetRequiredService<IWolverineRuntime>().RoutingFor(typeof(EnviarEmail)).Routes.Should().BeEmpty();
        await escopo.ServiceProvider.GetRequiredService<IMessageBus>().PublishAsync(email);
        await using NpgsqlConnection banco = new(fixture.ConnectionString);
        await banco.OpenAsync();
        foreach (string tabela in new[] { "wolverine.wolverine_outgoing_envelopes", "wolverine_queues.wolverine_queue_email_envio", "wolverine_queues.wolverine_queue_email_envio_scheduled", "wolverine.wolverine_incoming_envelopes", "wolverine.wolverine_dead_letters" })
        {
            await using NpgsqlCommand comando = new($"SELECT count(*) FROM {tabela} WHERE position(convert_to(@id, 'UTF8') in body) > 0", banco);
            comando.Parameters.AddWithValue("id", _id.ToString());
            Convert.ToInt64(await comando.ExecuteScalarAsync(), System.Globalization.CultureInfo.InvariantCulture).Should().Be(0);
        }
        (await ContarPedidosAsync()).Should().Be(0);
    }

    private async Task<Guid> InserirAsync(int tentativas, string finalidade = "instalacao.codigo", bool agendada = false)
    {
        Envelope mensagem = MontarMensagemAntiga(tentativas, finalidade);
        _entregas.Add(mensagem.Id);
        await using NpgsqlConnection banco = new(fixture.ConnectionString);
        await banco.OpenAsync();
        await using NpgsqlCommand comando = new(SqlDeInsercao(agendada), banco);
        comando.Parameters.AddWithValue("id", mensagem.Id);
        comando.Parameters.AddWithValue("corpo", EnvelopeSerializer.Serialize(mensagem));
        comando.Parameters.AddWithValue("tipo", mensagem.MessageType!);
        await comando.ExecuteNonQueryAsync();
        return mensagem.Id;
    }

    private Envelope MontarMensagemAntiga(int tentativas, string finalidade)
    {
        string json = $$"""{"mensagemId":"{{_id}}","destinatario":"{{_endereco}}","assunto":"{{_assunto}}","corpoTexto":"{{_texto}}","corpoHtml":"<p>{{_texto}}</p>","finalidade":"{{finalidade}}"}""";
        return new Envelope()
        {
            Id = Guid.NewGuid(),
            MessageType = "Unifesspa.UniPlus.Application.Abstractions.Email.EnviarEmail",
            ContentType = "application/json",
            Data = Encoding.UTF8.GetBytes(json),
            Attempts = tentativas,
            Destination = new Uri("postgresql://email_envio/")
        };
    }

    private static string SqlDeInsercao(bool agendada) => agendada
        ? "INSERT INTO wolverine_queues.wolverine_queue_email_envio_scheduled (id, body, message_type, keep_until, execution_time) VALUES (@id, @corpo, @tipo, NULL, clock_timestamp())"
        : "INSERT INTO wolverine_queues.wolverine_queue_email_envio (id, body, message_type, keep_until, \"timestamp\") VALUES (@id, @corpo, @tipo, NULL, clock_timestamp())";

    private async Task<int> ContarPedidoAsync(int situacao, bool incerto)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        return await db.Database.SqlQuery<int>($"SELECT count(*)::int AS \"Value\" FROM plataforma.pedidos_de_email WHERE id = {_id} AND situacao = {situacao} AND (conteudo_cifrado IS NOT NULL) = {incerto} AND (incerto_em IS NOT NULL) = {incerto}").SingleAsync();
    }

    private async Task<int> ContarIncertoLimpoAsync()
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        return await db.Database.SqlQuery<int>($"SELECT count(*)::int AS \"Value\" FROM plataforma.pedidos_de_email WHERE id = {_id} AND situacao = 3 AND conteudo_cifrado IS NULL AND incerto_em IS NOT NULL").SingleAsync();
    }

    private async Task<int> ContarPedidosAsync()
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        return await db.Database.SqlQuery<int>($"SELECT count(*)::int AS \"Value\" FROM plataforma.pedidos_de_email WHERE id = {_id}").SingleAsync();
    }

    private async Task AguardarFilaVaziaAsync() => await AguardarAsync(async () => await ContarFilaAsync() == 0 ? 1 : 0);

    private async Task<int> ContarFilaAsync()
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        string id = _id.ToString();
        return await db.Database.SqlQuery<int>($"SELECT count(*)::int AS \"Value\" FROM wolverine_queues.wolverine_queue_email_envio WHERE position(convert_to({id}, 'UTF8') in body) > 0").SingleAsync();
    }

    private async Task ConferirMortasAsync()
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        string id = _id.ToString();
        int quantidade = await db.Database.SqlQuery<int>($"SELECT count(*)::int AS \"Value\" FROM wolverine.wolverine_dead_letters WHERE position(convert_to({id}, 'UTF8') in body) > 0").SingleAsync();
        quantidade.Should().Be(0);
    }

    private async Task ConferirAusenciaDeEntregaAsync()
    {
        string[] tabelas = ["wolverine.wolverine_outgoing_envelopes", "wolverine_queues.wolverine_queue_email_envio",
            "wolverine_queues.wolverine_queue_email_envio_scheduled"];
        await using NpgsqlConnection banco = new(fixture.ConnectionString);
        await banco.OpenAsync();
        foreach (string tabela in tabelas)
        {
            await using NpgsqlCommand comando = new($"SELECT count(*) FROM {tabela} WHERE message_type ILIKE '%EntregarEmail%' AND position(convert_to(@id, 'UTF8') in body) > 0", banco);
            comando.Parameters.AddWithValue("id", _id.ToString());
            Convert.ToInt64(await comando.ExecuteScalarAsync(), System.Globalization.CultureInfo.InvariantCulture).Should().Be(0);
        }
    }

    private async Task ConferirTabelasAsync()
    {
        string[] tabelas = ["wolverine.wolverine_outgoing_envelopes", "wolverine_queues.wolverine_queue_email_envio",
            "wolverine_queues.wolverine_queue_email_envio_scheduled", "wolverine.wolverine_incoming_envelopes", "wolverine.wolverine_dead_letters"];
        await using NpgsqlConnection banco = new(fixture.ConnectionString);
        await banco.OpenAsync();
        foreach (string tabela in tabelas)
            foreach ((string tipo, string valor) in new[] { ("endereço", _endereco), ("assunto", _assunto), ("texto", _texto) })
                await ConferirValorAsync(banco, tabela, tipo, valor);
    }

    private static async Task ConferirValorAsync(NpgsqlConnection banco, string tabela, string tipo, string valor)
    {
        // O Wolverine guarda o corpo dos recebidos concluídos até a limpeza padrão.
        string filtro = tabela == "wolverine.wolverine_incoming_envelopes" ? " AND status IS DISTINCT FROM 'Handled'" : "";
        await using NpgsqlCommand comando = new($"SELECT count(*) FROM {tabela} WHERE position(convert_to(@valor, 'UTF8') in body) > 0{filtro}", banco);
        comando.Parameters.AddWithValue("valor", valor);
        Convert.ToInt64(await comando.ExecuteScalarAsync(), System.Globalization.CultureInfo.InvariantCulture).Should().Be(0, "tabela {0}, tipo {1}", tabela, tipo);
    }

    private async Task AguardarConsumoAsync(bool permitirAusentes = false) => await AguardarAsync(async () =>
        await ContarFilaAsync() == 0 && await RecebidosConcluidosAsync(permitirAusentes) ? 1 : 0);

    private async Task<bool> RecebidosConcluidosAsync(bool permitirAusentes)
    {
        await using NpgsqlConnection banco = new(fixture.ConnectionString);
        await banco.OpenAsync();
        string condicao = permitirAusentes ? "status IS DISTINCT FROM 'Handled'" : "status = 'Handled'";
        await using NpgsqlCommand comando = new($"SELECT count(*) FROM wolverine.wolverine_incoming_envelopes WHERE id = ANY(@ids) AND {condicao}", banco);
        comando.Parameters.AddWithValue("ids", _entregas.ToArray());
        return Convert.ToInt64(await comando.ExecuteScalarAsync(), System.Globalization.CultureInfo.InvariantCulture) == (permitirAusentes ? 0 : _entregas.Count);
    }

    private async Task AguardarAsync(Func<Task<int>> contar)
    {
        DateTime limite = DateTime.UtcNow.AddSeconds(60);
        while (DateTime.UtcNow < limite && await contar() == 0) await Task.Delay(200);
        int resultado = await contar();
        string diagnostico = resultado == 1 ? "" : await DiagnosticoAsync();
        resultado.Should().Be(1, "{0}", diagnostico);
    }

    private async Task<string> DiagnosticoAsync()
    {
        string[] tabelas = ["wolverine_queues.wolverine_queue_email_envio", "wolverine_queues.wolverine_queue_email_envio_scheduled",
            "wolverine.wolverine_incoming_envelopes", "wolverine.wolverine_dead_letters"];
        await using NpgsqlConnection banco = new(fixture.ConnectionString);
        await banco.OpenAsync();
        List<string> contagens = [];
        foreach (string tabela in tabelas) contagens.Add(await ContagemParaDiagnosticoAsync(banco, tabela));
        return $"contagens: {string.Join(", ", contagens)}";
    }

    private async Task<string> ContagemParaDiagnosticoAsync(NpgsqlConnection banco, string tabela)
    {
        await using NpgsqlCommand comando = new($"SELECT count(*) FROM {tabela} WHERE id = ANY(@ids) OR position(convert_to(@pedido, 'UTF8') in body) > 0", banco);
        comando.Parameters.AddWithValue("ids", _entregas.Append(_id).ToArray());
        comando.Parameters.AddWithValue("pedido", _id.ToString());
        return $"{tabela}: {await comando.ExecuteScalarAsync()}";
    }
}
