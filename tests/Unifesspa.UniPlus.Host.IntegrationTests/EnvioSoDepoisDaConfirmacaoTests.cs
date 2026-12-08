namespace Unifesspa.UniPlus.Host.IntegrationTests;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Npgsql;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Application.Abstractions.Persistence;
using Unifesspa.UniPlus.Configuracao.Application.Commands.ModelosDeDocumento;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.ModelosDeDocumento;
using Unifesspa.UniPlus.Configuracao.Domain.ModelosDeDocumento.Eventos;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Host.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.Host.IntegrationTests.Transacao;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;

using Wolverine;
using Wolverine.Postgresql;
using Wolverine.Runtime;

using ICommandBus = Unifesspa.UniPlus.Application.Abstractions.Messaging.ICommandBus;

[Collection(MonolitoHostCollection.Name)]
public sealed class EnvioSoDepoisDaConfirmacaoTests : IDisposable
{
    private const string Fila = "teste_envio_apos_confirmacao";
    private readonly MonolitoPostgresFixture _fixture;
    private readonly WebApplicationFactory<HostAssemblyMarker> _host;

    public EnvioSoDepoisDaConfirmacaoTests(MonolitoPostgresFixture fixture)
    {
        ArgumentNullException.ThrowIfNull(fixture);
        _fixture = fixture;
        _host = fixture.Factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(static services =>
            services.ConfigureWolverine(static options => options.PublishMessage<CopiaDoArquivoDoModeloSolicitadaEvent>()
                .ToPostgresqlQueue("teste-envio-apos-confirmacao"))));
    }

    [Fact(DisplayName = "A confirmação torna o modelo visível e entrega a mensagem uma vez")]
    public async Task Confirmar_DepoisDoComando_GravaEEnviaUmaVez()
    {
        Guid tipoId = await SemeaduraDeModelo.SemearTipoAsync(_host.Services);
        await using NpgsqlConnection conexao = await AbrirConexaoAsync();
        await using NpgsqlTransaction banco = await conexao.BeginTransactionAsync();
        TransacaoDoPedidoComChave transacao = CriarTransacao(conexao, banco);
        using IDisposable ativo = transacao.Ativar();
        Guid id = await SemeaduraDeModelo.SemearModeloAsync(_host.Services, tipoId);
        await EnviarAsync(id);
        await ConferirEstadoAsync(id, ativo: false, mensagens: 0);
        await transacao.ConfirmarSemEnviarAsync();
        await ConferirEstadoAsync(id, ativo: true, mensagens: 0, saida: true);
        await EnviarEConferirAsync(transacao, id);
    }

    [Fact(DisplayName = "O rollback descarta a alteração e a mensagem")]
    public async Task Desfazer_DepoisDoComando_NaoGravaNemEnvia()
    {
        Guid tipoId = await SemeaduraDeModelo.SemearTipoAsync(_host.Services);
        await using NpgsqlConnection conexao = await AbrirConexaoAsync();
        await using NpgsqlTransaction banco = await conexao.BeginTransactionAsync();
        TransacaoDoPedidoComChave transacao = CriarTransacao(conexao, banco);
        using IDisposable ativo = transacao.Ativar();
        Guid id = await SemeaduraDeModelo.SemearModeloAsync(_host.Services, tipoId);
        await EnviarAsync(id);
        await ConferirEstadoAsync(id, ativo: false, mensagens: 0);
        await transacao.DesfazerAsync();
        await ConferirEstadoAsync(id, ativo: false, mensagens: 0);
    }

    [Fact(DisplayName = "O comando sem transação do pedido continua gravando e enviando")]
    public async Task Comando_SemTransacaoDoPedido_GravaEEnvia()
    {
        Guid tipoId = await SemeaduraDeModelo.SemearTipoAsync(_host.Services);
        Guid id = await SemeaduraDeModelo.SemearModeloAsync(_host.Services, tipoId);
        await EnviarAsync(id);
        await AguardarMensagemAsync(id);
        await ConferirEstadoAsync(id, ativo: true, mensagens: 1);
    }

    private async Task EnviarEConferirAsync(TransacaoDoPedidoComChave transacao, Guid id)
    {
        await transacao.EnviarAsync();
        await AguardarMensagemAsync(id);
        await ConferirEstadoAsync(id, ativo: true, mensagens: 1);
    }

    private TransacaoDoPedidoComChave CriarTransacao(NpgsqlConnection conexao, NpgsqlTransaction transacao) =>
        new(conexao, transacao, _host.Services.GetRequiredService<IWolverineRuntime>());

    private async Task<NpgsqlConnection> AbrirConexaoAsync()
    {
        NpgsqlConnection conexao = new(_fixture.ConnectionString);
        await conexao.OpenAsync();
        return conexao;
    }

    private async Task EnviarAsync(Guid id)
    {
        await using AsyncServiceScope escopo = _host.Services.CreateAsyncScope();
        (await escopo.ServiceProvider.GetRequiredService<ICommandBus>()
            .Send(new AtivarModeloDeDocumentoCommand(id), CancellationToken.None)).IsSuccess.Should().BeTrue();
    }

    private async Task ConferirEstadoAsync(Guid id, bool ativo, int mensagens, bool saida = false)
    {
        using IDisposable suspensao = AmbienteDoPedido.Suspender();
        await using AsyncServiceScope escopo = _host.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        ModeloDeDocumento? modelo = await db.ModelosDeDocumentoDoCadastro.AsNoTracking().SingleOrDefaultAsync(m => m.Id == id);
        if (ativo) modelo!.Situacao.Should().Be(SituacaoDoModeloDeDocumento.Ativo);
        else modelo.Should().BeNull();
        (await ConsultasDaTransacaoNoBanco.NaFilaAsync(_host.Services, Fila, id.ToString())).Should().Be(mensagens);
        string[] destinos = await ConsultasDaTransacaoNoBanco.DestinosNoOutboxAsync(_host.Services, id.ToString());
        if (saida) destinos.Should().BeEquivalentTo("postgresql://configuracao_modelos_ao_acervo/", $"postgresql://{Fila}/");
        else destinos.Should().BeEmpty();
    }

    private async Task AguardarMensagemAsync(Guid id)
    {
        using IDisposable suspensao = AmbienteDoPedido.Suspender();
        await ConsultasDaTransacaoNoBanco.AguardarMensagemAsync(_host.Services, Fila, id.ToString());
    }

    public void Dispose() => _host.Dispose();
}
