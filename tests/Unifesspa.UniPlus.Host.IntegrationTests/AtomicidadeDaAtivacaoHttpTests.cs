namespace Unifesspa.UniPlus.Host.IntegrationTests;

using System.Data.Common;
using System.Net;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

using Npgsql;

using Unifesspa.UniPlus.Configuracao.Application.Permissoes;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.ModelosDeDocumento.Eventos;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Host.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.Host.IntegrationTests.Transacao;
using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;

using Wolverine;
using Wolverine.Postgresql;

[Collection(MonolitoHostCollection.Name)]
public sealed class AtomicidadeDaAtivacaoHttpTests(MonolitoPostgresFixture fixture)
{
    private const string Conta = "conta_teste_ativacao";
    private const string Fila = "teste-atomicidade-ativacao";
    private const string TabelaDaFila = "teste_atomicidade_ativacao";

    [Fact(DisplayName = "Falha da cifra desfaz a ativação, a saída e a chave")]
    public async Task Ativar_CifraFalha_DesfazNegocioSaidaEChave()
    {
        string? situacaoNaCifra = null;
        Guid id = Guid.Empty;
        CifraDeTeste cifra = new() { FalharSempre = true, AntesDeFalhar = async ct => situacaoNaCifra = await ObservarModeloAsync(id, ct) };
        using WebApplicationFactory<HostAssemblyMarker> host = CriarHost(cifra);
        using HttpClient cliente = await AtomicidadeHttp.ClienteAsync(host, Conta, PermissaoConfiguracao.ModelosDocumentoManter);
        id = await SemearAsync(host);
        string chave = Guid.NewGuid().ToString();
        using HttpResponseMessage resposta = await AtivarAsync(cliente, id, chave);
        resposta.StatusCode.Should().Be(HttpStatusCode.InternalServerError);
        situacaoNaCifra.Should().Be("ATIVO");
        await ConferirModeloAsync(host, id, SituacaoDoModeloDeDocumento.Inativo);
        await ConferirMensagensAsync(host, id, 0, 0);
        await ConferirChaveAsync(chave, concluida: false);
    }

    [Fact(DisplayName = "Ativação confirma negócio, mensagem e resposta e reproduz sem reenviar")]
    public async Task Ativar_ComChave_ConfirmaEReproduzSemNovaMensagem()
    {
        using WebApplicationFactory<HostAssemblyMarker> host = CriarHost(new CifraDeTeste());
        using HttpClient cliente = await AtomicidadeHttp.ClienteAsync(host, Conta, PermissaoConfiguracao.ModelosDocumentoManter);
        Guid id = await SemearAsync(host);
        string chave = Guid.NewGuid().ToString();
        using HttpResponseMessage resposta = await AtivarAsync(cliente, id, chave);
        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent);
        await ConsultasDaTransacaoNoBanco.AguardarMensagemAsync(host.Services, TabelaDaFila, id.ToString());
        await ConferirAtivacaoAsync(host, id, chave);
        await AtomicidadeHttp.ConferirReplayAsync(() => AtivarAsync(cliente, id, chave), resposta, resposta.StatusCode);
        (await ConsultasDaTransacaoNoBanco.NaFilaAsync(host.Services, TabelaDaFila, id.ToString())).Should().Be(1);
    }

    private async Task ConferirAtivacaoAsync(WebApplicationFactory<HostAssemblyMarker> host, Guid id, string chave)
    {
        await ConferirModeloAsync(host, id, SituacaoDoModeloDeDocumento.Ativo);
        await ConferirChaveAsync(chave, concluida: true);
    }

    private WebApplicationFactory<HostAssemblyMarker> CriarHost(CifraDeTeste cifra) => fixture.Factory.WithWebHostBuilder(builder =>
        builder.ConfigureTestServices(services =>
        {
            services.TrocarServicoDeTeste(ServiceDescriptor.Singleton<TimeProvider>(new FakeTimeProvider(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero))));
            services.TrocarServicoDeTeste(ServiceDescriptor.Singleton<IUniPlusEncryptionService>(cifra));
            services.ConfigureWolverine(static options => options.PublishMessage<CopiaDoArquivoDoModeloSolicitadaEvent>().ToPostgresqlQueue(Fila));
        }));

    private static async Task<Guid> SemearAsync(WebApplicationFactory<HostAssemblyMarker> host)
    {
        Guid tipo = await SemeaduraDeModelo.SemearTipoAsync(host.Services);
        return await SemeaduraDeModelo.SemearModeloAsync(host.Services, tipo);
    }

    private static Task<HttpResponseMessage> AtivarAsync(HttpClient cliente, Guid id, string chave) =>
        AtomicidadeHttp.PostarAsync(cliente, $"/api/configuracao/admin/modelos-documento/{id}/ativacao", chave);

    private static async Task ConferirModeloAsync(WebApplicationFactory<HostAssemblyMarker> host, Guid id, SituacaoDoModeloDeDocumento situacao)
    {
        await using AsyncServiceScope escopo = host.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        (await db.ModelosDeDocumentoDoCadastro.AsNoTracking().SingleAsync(m => m.Id == id)).Situacao.Should().Be(situacao);
    }

    private async Task ConferirChaveAsync(string chave, bool concluida)
    {
        await using NpgsqlConnection conexao = new(fixture.ConnectionString);
        await conexao.OpenAsync();
        await using NpgsqlCommand comando = new("SELECT status, situacao_http_da_resposta, corpo_da_resposta_cifrado FROM plataforma.chaves_de_idempotencia WHERE chave = @chave", conexao);
        comando.Parameters.AddWithValue("chave", chave);
        await using NpgsqlDataReader leitor = await comando.ExecuteReaderAsync();
        (await leitor.ReadAsync()).Should().Be(concluida);
        if (!concluida) return;
        leitor.GetString(0).Should().Be("CONCLUIDA");
        leitor.GetInt32(1).Should().Be(204);
        leitor.IsDBNull(2).Should().BeFalse();
        (await leitor.ReadAsync()).Should().BeFalse();
    }

    private static async Task ConferirMensagensAsync(WebApplicationFactory<HostAssemblyMarker> host, Guid id, int fila, int saida)
    {
        (await ConsultasDaTransacaoNoBanco.NaFilaAsync(host.Services, TabelaDaFila, id.ToString())).Should().Be(fila);
        (await ConsultasDaTransacaoNoBanco.NoOutboxAsync(host.Services, id.ToString())).Should().Be(saida);
    }

    private static async Task<string?> ObservarModeloAsync(Guid id, CancellationToken cancellationToken)
    {
        TransacaoDoPedidoComChave pedido = TransacaoDoPedidoComChave.Atual!;
        await using DbCommand comando = pedido.Conexao.CreateCommand();
        comando.Transaction = pedido.Transacao;
        comando.CommandText = "SELECT situacao FROM configuracao.modelos_documento WHERE id = @id";
        DbParameter parametro = comando.CreateParameter();
        parametro.ParameterName = "id";
        parametro.Value = id;
        comando.Parameters.Add(parametro);
        return (string?)await comando.ExecuteScalarAsync(cancellationToken);
    }
}
