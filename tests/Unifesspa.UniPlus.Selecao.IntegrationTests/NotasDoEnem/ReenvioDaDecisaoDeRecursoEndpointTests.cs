namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Npgsql;

using Outbox.Cascading;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Events;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDaCorrecaoNoCalculo;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDaImportacaoDeNotasDeTeste;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDasDecisoesPorAplicar;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDoCalculoPelaRota;

[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class ReenvioDaDecisaoDeRecursoEndpointTests(CascadingFixture fixture) : IAsyncLifetime
{
    private readonly ApoioDoCalculoPelaRota _apoio = new(fixture);

    public Task InitializeAsync() => ConcessoesDeTeste.RemoverDaPessoaAsync(fixture.Factory.Services, Marlene);

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact(DisplayName = "O reenvio aplica a decisão favorável e o cálculo usa a nota corrigida")]
    public async Task Reenviar_DecisaoFavoravel_AplicaERegistra()
    {
        Cenario cenario = await _apoio.PrepararComNotasAsync();
        await using WebApplicationFactory<HostAssemblyMarker> host = HostComCalculoDeTeste.Criar(fixture, umaOpcao: true);
        await PublicarPreliminarAsync(fixture, host, cenario);
        DecisaoDeRecursoSobreNotaEvent evento = await CriarDecisaoAsync(fixture, host, cenario, SentidoDoMotivo.Favoravel);
        DateTimeOffset antes = DateTimeOffset.UtcNow.AddSeconds(-1);
        ConferirResultado(await ReenviarAsync(host, cenario, evento.DecisaoId, Guid.NewGuid().ToString()), "APLICADA");
        DateTimeOffset depois = DateTimeOffset.UtcNow.AddSeconds(1);
        await ConferirEfeitosAsync(host, evento, 1, 5, 1, 1);
        await ConferirRegistroAsync(host, evento, antes, depois);
        await CorpoAsync(await PedirAsync(host, cenario, item: HostComCalculoDeTeste.Definitivo.Id), HttpStatusCode.Created);
        List<ParticipacaoNoCalculo> participacoes = await ParticipacoesAsync(_apoio, cenario);
        participacoes.Where(p => p.InscricaoId == cenario.Inscricoes[1]).Select(p => p.NotaFinal).Should().Contain(900m);
    }

    [Fact(DisplayName = "O reenvio aplica decisão desfavorável sem gravar outra nota")]
    public async Task Reenviar_DecisaoDesfavoravel_NaoGravaNota()
    {
        Cenario cenario = await _apoio.PrepararComNotasAsync();
        await using WebApplicationFactory<HostAssemblyMarker> host = HostComCalculoDeTeste.Criar(fixture, umaOpcao: true);
        DecisaoDeRecursoSobreNotaEvent evento = await CriarDecisaoAsync(fixture, host, cenario, SentidoDoMotivo.Desfavoravel);
        ConferirResultado(await ReenviarAsync(host, cenario, evento.DecisaoId, Guid.NewGuid().ToString()), "APLICADA");
        await ConferirEfeitosAsync(host, evento, 0, 0, 1, 1);
    }

    [Fact(DisplayName = "A mesma chave repete a resposta e outra chave registra que a decisão já foi aplicada")]
    public async Task Reenviar_ChavesIguaisEDiferentes_RegistraCadaPedidoNovo()
    {
        Cenario cenario = await _apoio.PrepararComNotasAsync();
        await using WebApplicationFactory<HostAssemblyMarker> host = HostComCalculoDeTeste.Criar(fixture, umaOpcao: true);
        DecisaoDeRecursoSobreNotaEvent evento = await CriarDecisaoAsync(fixture, host, cenario, SentidoDoMotivo.Favoravel);
        string chave = Guid.NewGuid().ToString();
        JsonElement primeira = await ReenviarAsync(host, cenario, evento.DecisaoId, chave);
        JsonElement repetida = await ReenviarAsync(host, cenario, evento.DecisaoId, chave);
        ConferirResultado(primeira, "APLICADA");
        repetida.GetRawText().Should().Be(primeira.GetRawText());
        await ConferirEfeitosAsync(host, evento, 1, 5, 1, 1);
        ConferirResultado(await ReenviarAsync(host, cenario, evento.DecisaoId, Guid.NewGuid().ToString()), "JA_APLICADA");
        await ConferirEfeitosAsync(host, evento, 1, 5, 1, 2);
    }

    [Fact(DisplayName = "O reenvio sem chave é recusado sem gravar a tentativa")]
    public async Task Reenviar_SemChave_Recusa()
    {
        Cenario cenario = await _apoio.PrepararComNotasAsync();
        await using WebApplicationFactory<HostAssemblyMarker> host = HostComCalculoDeTeste.Criar(fixture, umaOpcao: true);
        DecisaoDeRecursoSobreNotaEvent evento = await CriarDecisaoAsync(fixture, host, cenario, SentidoDoMotivo.Favoravel);
        using HttpClient cliente = host.CreateClient();
        using HttpResponseMessage resposta = await EnviarAsync(cliente, HttpMethod.Post, $"{Rota(cenario)}/{evento.DecisaoId}/reenvios", Marlene, null);
        resposta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        await ConferirEfeitosAsync(host, evento, 0, 0, 0, 0);
    }

    [Fact(DisplayName = "A decisão de outro processo não pode ser reenviada")]
    public async Task Reenviar_DecisaoDeOutroProcesso_NaoEncontra()
    {
        Cenario origem = await _apoio.PrepararComNotasAsync();
        Cenario outro = await _apoio.PrepararComNotasAsync();
        await using WebApplicationFactory<HostAssemblyMarker> host = HostComCalculoDeTeste.Criar(fixture, umaOpcao: true);
        DecisaoDeRecursoSobreNotaEvent evento = await CriarDecisaoAsync(fixture, host, origem, SentidoDoMotivo.Favoravel);
        using HttpClient cliente = host.CreateClient();
        using HttpResponseMessage resposta = await EnviarAsync(cliente, HttpMethod.Post,
            $"{Rota(outro)}/{evento.DecisaoId}/reenvios", Marlene, Guid.NewGuid().ToString());
        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
        await ConferirEfeitosAsync(host, evento, 0, 0, 0, 0);
    }

    [Theory(DisplayName = "O banco impede alteração ou exclusão dos reenvios")]
    [InlineData("UPDATE selecao.reenvios_da_decisao_sobre_nota SET id = id WHERE decisao_id = @decisao")]
    [InlineData("DELETE FROM selecao.reenvios_da_decisao_sobre_nota WHERE decisao_id = @decisao")]
    [InlineData("TRUNCATE selecao.reenvios_da_decisao_sobre_nota")]
    public async Task AlterarReenvio_OperacaoProibida_Recusa(string comando)
    {
        ArgumentNullException.ThrowIfNull(comando);
        Cenario cenario = await _apoio.PrepararComNotasAsync();
        await using WebApplicationFactory<HostAssemblyMarker> host = HostComCalculoDeTeste.Criar(fixture, umaOpcao: true);
        DecisaoDeRecursoSobreNotaEvent evento = await CriarDecisaoAsync(fixture, host, cenario, SentidoDoMotivo.Favoravel);
        ConferirResultado(await ReenviarAsync(host, cenario, evento.DecisaoId, Guid.NewGuid().ToString()), "APLICADA");
        await ConferirProtecaoAsync(comando, evento.DecisaoId);
        await ConferirEfeitosAsync(host, evento, 1, 5, 1, 1);
    }

    private async Task ConferirProtecaoAsync(string sql, Guid decisao)
    {
        await using NpgsqlConnection conexao = new(fixture.ConnectionString);
        await conexao.OpenAsync();
        await using NpgsqlTransaction transacao = await conexao.BeginTransactionAsync();
        await using NpgsqlCommand comando = new(sql, conexao, transacao);
        comando.Parameters.AddWithValue("decisao", decisao);
        Func<Task> executar = async () => await comando.ExecuteNonQueryAsync();
        PostgresException erro = (await executar.Should().ThrowAsync<PostgresException>()).Which;
        erro.SqlState.Should().Be(PostgresErrorCodes.CheckViolation);
        erro.TableName.Should().Be("reenvios_da_decisao_sobre_nota");
        await transacao.RollbackAsync();
    }

    private static async Task ConferirRegistroAsync(WebApplicationFactory<HostAssemblyMarker> host,
        DecisaoDeRecursoSobreNotaEvent evento, DateTimeOffset antes, DateTimeOffset depois)
    {
        await using AsyncServiceScope escopo = host.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        ReenvioDaDecisaoSobreNota registro = await banco.Set<ReenvioDaDecisaoSobreNota>().SingleAsync(r => r.DecisaoId == evento.DecisaoId);
        registro.ReenviadaPorEmissor.Should().Be(TestAuthHandler.DefaultIssuer);
        registro.ReenviadaPorContaId.Should().Be(Marlene);
        registro.ReenviadaEm.Should().BeOnOrAfter(antes).And.BeOnOrBefore(depois);
        registro.Resultado.Should().Be(ResultadoDoReenvioDaDecisao.Aplicada);
        registro.Causa.Should().BeNull();
    }
}
