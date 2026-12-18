namespace Unifesspa.UniPlus.Host.IntegrationTests.Email;

using System.Globalization;
using System.Text;

using AwesomeAssertions;

using Npgsql;

using Wolverine;
using Wolverine.Runtime.Serialization;

public sealed class ConversaoComFalhaNoCommitNoHostTests(MonolitoComFalhaNaConversaoFixture fixture)
    : IClassFixture<MonolitoComFalhaNaConversaoFixture>
{
    private readonly Guid _id = Guid.NewGuid();
    private readonly Guid _entrega = Guid.NewGuid();

    [Fact]
    public async Task Conversar_FalhaUmaVezNoCommit_DesfazTudoEEnviaUmaVez()
    {
        fixture.Factory.Transporte.Enviados.Clear();
        fixture.Factory.Falha.Armar(1, _id);
        await InserirAsync();
        await AguardarAsync(async () => await ContarAsync("plataforma.pedidos_de_email", "id = @pedido AND situacao = 1 AND conteudo_cifrado IS NULL") == 1);
        await AguardarConsumoAsync();
        fixture.Factory.Falha.Disparos.Should().Be(1);
        fixture.Factory.Falha.PedidosNaTransacaoDaUltimaFalha.Should().Be(1);
        (await ContarAsync("plataforma.pedidos_de_email", "id = @pedido")).Should().Be(1);
        fixture.Factory.Transporte.Enviados.Should().ContainSingle().Which.Should().Be(_id);
        await ConferirFilasAsync();
    }

    [Fact]
    public async Task Conversar_FalhaSempreNoCommit_NaoCriaPedidoNemEnviaENaoPerdeAMensagem()
    {
        fixture.Factory.Transporte.Enviados.Clear();
        fixture.Factory.Falha.Armar(100, _id);
        await InserirAsync();
        await AguardarAsync(async () => fixture.Factory.Falha.Disparos >= 3 &&
            await ContarAsync("wolverine_queues.wolverine_queue_email_envio", "id = @entrega") == 0);
        await Task.Delay(TimeSpan.FromSeconds(8));
        fixture.Factory.Falha.Disparos.Should().Be(3);
        fixture.Factory.Falha.Desarmar();
        (await ContarAsync("plataforma.pedidos_de_email", "id = @pedido")).Should().Be(0);
        fixture.Factory.Transporte.Enviados.Should().BeEmpty();
        await ConferirFilasAsync();
        await ConferirEntregaAsync();
    }

    private async Task ConferirEntregaAsync()
    {
        await using NpgsqlConnection banco = new(fixture.ConnectionString);
        await banco.OpenAsync();
        await using NpgsqlCommand comando = new("SELECT status FROM wolverine.wolverine_incoming_envelopes WHERE id = @entrega", banco);
        comando.Parameters.AddWithValue("entrega", _entrega);
        string status = await comando.ExecuteScalarAsync() as string ?? "ausente";
        // A marca de tratada está na transação desfeita; a mensagem não se perde.
        status.Should().BeOneOf(["Handled", "Incoming"], "o status real é {0}", status);
    }

    private async Task InserirAsync()
    {
        string json = $$"""{"mensagemId":"{{_id}}","destinatario":"teste@exemplo.test","assunto":"Teste","corpoTexto":"Teste","corpoHtml":"<p>Teste</p>","finalidade":"instalacao.codigo"}""";
        Envelope mensagem = new() { Id = _entrega, MessageType = "Unifesspa.UniPlus.Application.Abstractions.Email.EnviarEmail", ContentType = "application/json", Data = Encoding.UTF8.GetBytes(json), Attempts = 0, Destination = new Uri("postgresql://email_envio/") };
        await using NpgsqlConnection banco = new(fixture.ConnectionString);
        await banco.OpenAsync();
        await using NpgsqlCommand comando = new("INSERT INTO wolverine_queues.wolverine_queue_email_envio (id, body, message_type, keep_until, \"timestamp\") VALUES (@id, @corpo, @tipo, NULL, clock_timestamp())", banco);
        comando.Parameters.AddWithValue("id", _entrega);
        comando.Parameters.AddWithValue("corpo", EnvelopeSerializer.Serialize(mensagem));
        comando.Parameters.AddWithValue("tipo", mensagem.MessageType!);
        await comando.ExecuteNonQueryAsync();
    }

    private async Task AguardarConsumoAsync(int disparos = 1) => await AguardarAsync(async () =>
        await ContarAsync("wolverine_queues.wolverine_queue_email_envio", "id = @entrega") == 0 &&
        await ContarAsync("wolverine.wolverine_incoming_envelopes", "id = @entrega AND status = 'Handled'") == 1 &&
        fixture.Factory.Falha.Disparos >= disparos);

    private async Task ConferirFilasAsync()
    {
        string[] tabelas = ["wolverine.wolverine_dead_letters", "wolverine_queues.wolverine_queue_email_envio", "wolverine_queues.wolverine_queue_email_envio_scheduled"];
        foreach (string tabela in tabelas)
            (await ContarAsync(tabela, "id = @entrega OR position(convert_to(@texto, 'UTF8') in body) > 0")).Should().Be(0, tabela);
    }

    private async Task<long> ContarAsync(string tabela, string condicao)
    {
        await using NpgsqlConnection banco = new(fixture.ConnectionString);
        await banco.OpenAsync();
        await using NpgsqlCommand comando = new($"SELECT count(*) FROM {tabela} WHERE {condicao}", banco);
        comando.Parameters.AddWithValue("pedido", _id);
        comando.Parameters.AddWithValue("entrega", _entrega);
        comando.Parameters.AddWithValue("texto", _id.ToString());
        return Convert.ToInt64(await comando.ExecuteScalarAsync(), CultureInfo.InvariantCulture);
    }

    private async Task AguardarAsync(Func<Task<bool>> condicao)
    {
        DateTime limite = DateTime.UtcNow.AddSeconds(60);
        while (DateTime.UtcNow < limite && !await condicao()) await Task.Delay(200);
        bool concluido = await condicao();
        string diagnostico = concluido ? "" : await DiagnosticoAsync();
        concluido.Should().BeTrue("o processamento deve terminar em 60 segundos: {0}", diagnostico);
    }

    private async Task<string> DiagnosticoAsync()
    {
        string[] tabelas = ["wolverine_queues.wolverine_queue_email_envio", "wolverine_queues.wolverine_queue_email_envio_scheduled",
            "wolverine.wolverine_incoming_envelopes", "wolverine.wolverine_dead_letters"];
        List<string> contagens = [];
        foreach (string tabela in tabelas)
            contagens.Add($"{tabela}: {await ContarAsync(tabela, "id = @entrega OR position(convert_to(@texto, 'UTF8') in body) > 0")}");
        long concluidos = await ContarAsync("wolverine.wolverine_incoming_envelopes", "id = @entrega AND status = 'Handled'");
        return $"{string.Join(", ", contagens)}; concluídos: {concluidos}; falhas: {fixture.Factory.Falha.Disparos}";
    }
}
