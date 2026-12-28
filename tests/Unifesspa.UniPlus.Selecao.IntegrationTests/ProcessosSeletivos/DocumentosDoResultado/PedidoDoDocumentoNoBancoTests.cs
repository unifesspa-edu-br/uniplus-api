namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.DocumentosDoResultado;

using System.Net;

using AwesomeAssertions;

using JasperFx.CodeGeneration;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

using Npgsql;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.PublicacoesComContexto;
using Unifesspa.UniPlus.Testes.Compartilhado;

using Wolverine;
using Wolverine.Tracking;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDaImportacaoDeNotasDeTeste;

/// <summary>O pedido do documento do resultado passando pelo Wolverine, com a transação que o envolve e o banco real.</summary>
[Trait("Category", "Integration")]
[Collection(CascadingCollection.Name)]
public sealed class PedidoDoDocumentoNoBancoTests(CascadingFixture fixture) : IAsyncLifetime
{
    private const string Recusa = "recusa forçada ao confirmar o documento";

    private readonly ApoioDoCalculoPelaRota _apoio = new(fixture);
    private readonly WebApplicationFactory<HostAssemblyMarker> _calculo = HostComCalculoDeTeste.Criar(fixture, umaOpcao: true, comBancaDaClassificacao: true);
    private WebApplicationFactory<HostAssemblyMarker> _pedido = null!;

    public Task InitializeAsync()
    {
        _pedido = ComQuemPede(HostComCalculoDeTeste.Criar(fixture, umaOpcao: true, comBancaDaClassificacao: true));
        return ConcessoesDeTeste.RemoverDaPessoaAsync(fixture.Factory.Services, ApoioDoCalculoPelaRota.Marlene);
    }

    public async Task DisposeAsync()
    {
        await ExecutarAsync("""
            DROP TRIGGER IF EXISTS recusa_do_documento_de_teste ON selecao.documentos_do_resultado;
            DROP FUNCTION IF EXISTS selecao.recusa_do_documento_de_teste();
            """);
        await _pedido.DisposeAsync();
        await _calculo.DisposeAsync();
    }

    [Fact(DisplayName = "O documento e a mensagem que manda gerá-lo são gravados juntos")]
    public async Task Pedir_Confirmado_GravaODocumentoEEnviaAMensagem()
    {
        (Cenario processo, PedirDocumentoDoResultadoCommand comando) = await PrepararAsync();

        (ITrackedSession sessao, Result<Guid>? resposta, Exception? falha) = await PedirAsync(comando);

        falha.Should().BeNull();
        resposta!.IsSuccess.Should().BeTrue(resposta.Error?.Message);
        (await DocumentosAsync(processo.Processo.ProcessoId)).Should().Equal(resposta.Value);
        sessao.Sent.MessagesOf<GerarDocumentoDoResultado>().Should().Equal(new GerarDocumentoDoResultado(resposta.Value));
    }

    [Fact(DisplayName = "Se o banco recusa ao confirmar, nem o documento é gravado nem a mensagem sai")]
    public async Task Pedir_RecusaNaConfirmacao_DesfazOsDois()
    {
        (Cenario processo, PedirDocumentoDoResultadoCommand comando) = await PrepararAsync();
        await RecusarNaConfirmacaoAsync(processo.Processo.ProcessoId);

        (ITrackedSession sessao, _, Exception? falha) = await PedirAsync(comando);

        falha.Should().NotBeNull();
        // Quando a confirmação falha, o erro que chega é o de desfazer a transação já encerrada, sem o texto do banco.
        (await RecusasDoBancoAsync()).Should().BePositive();
        (await DocumentosAsync(processo.Processo.ProcessoId)).Should().BeEmpty();
        sessao.Sent.MessagesOf<GerarDocumentoDoResultado>().Should().BeEmpty();
    }

    // Quem pede vem de fora de uma requisição HTTP, e por isso a identidade e os assinantes são os do teste.
    private static WebApplicationFactory<HostAssemblyMarker> ComQuemPede(WebApplicationFactory<HostAssemblyMarker> host)
    {
        IUserContext usuario = Substitute.For<IUserContext>();
        usuario.UserId.Returns("conta-ficticia-do-pedido");
        usuario.NomeCompleto.Returns("Servidora Fictícia do Pedido");
        return host.WithWebHostBuilder(builder => builder.ConfigureTestServices(servicos =>
        {
            servicos.TrocarServicoDeTeste(ServiceDescriptor.Singleton<IAssinanteReader>(new AssinantesDoResultadoDeTeste()));
            servicos.TrocarServicoDeTeste(ServiceDescriptor.Scoped(_ => usuario));
            servicos.ConfigureWolverine(static opcoes =>
            {
                // O código gerado cria o contexto original; a troca exige gerar o código de novo.
                opcoes.CodeGeneration.TypeLoadMode = TypeLoadMode.Dynamic;
                opcoes.CodeGeneration.AlwaysUseServiceLocationFor<IUserContext>();
            });
        }));
    }

    private async Task<(Cenario Processo, PedirDocumentoDoResultadoCommand Comando)> PrepararAsync()
    {
        Cenario processo = await _apoio.PrepararComNotasAsync();
        Guid calculoId = (await ApoioDoCalculoPelaRota.CorpoAsync(
            await ApoioDoCalculoPelaRota.PedirAsync(_calculo, processo), HttpStatusCode.Created)).GetProperty("id").GetGuid();
        CalculoDaClassificacao calculo = await DocumentoPelaRotaDeTeste.DarPareceresAsync(fixture, calculoId);
        return (processo, new(processo.Processo.ProcessoId, new(HostComCalculoDeTeste.Resultado.Id, calculo.VersaoConfiguracaoId,
            new(FaseDoResultadoDeTeste.Fase.Id, UnidadesDeTeste.Cga.OrigemId))));
    }

    private async Task<(ITrackedSession Sessao, Result<Guid>? Resposta, Exception? Falha)> PedirAsync(PedirDocumentoDoResultadoCommand comando)
    {
        (Result<Guid>? Resposta, Exception? Falha) resultado = default;
        ITrackedSession sessao = await _pedido.Services.GetRequiredService<IHost>().TrackActivity()
            .DoNotAssertOnExceptionsDetected().Timeout(TimeSpan.FromSeconds(60))
            .ExecuteAndWaitAsync((Func<IMessageContext, Task>)(async contexto => resultado = await InvocarAsync(contexto, comando)));
        return (sessao, resultado.Resposta, resultado.Falha);
    }

    private static async Task<(Result<Guid>? Resposta, Exception? Falha)> InvocarAsync(IMessageContext contexto, PedirDocumentoDoResultadoCommand comando)
    {
        try
        {
            return (await contexto.InvokeAsync<Result<Guid>>(comando), null);
        }
        catch (Exception erro) when (erro is DbUpdateException or PostgresException or InvalidOperationException)
        {
            return (null, erro);
        }
    }

    private async Task<Guid[]> DocumentosAsync(Guid processoId)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        return await escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>().DocumentosDoResultado.AsNoTracking()
            .Where(documento => documento.ProcessoSeletivoId == processoId).Select(static documento => documento.Id).ToArrayAsync();
    }

    // Adiada para o fim da transação: o documento já foi inserido, e a mensagem já entrou nela, quando o banco recusa.
    private Task RecusarNaConfirmacaoAsync(Guid processoId) => ExecutarAsync($"""
        CREATE SEQUENCE selecao.recusas_do_documento_de_teste;
        CREATE FUNCTION selecao.recusa_do_documento_de_teste() RETURNS trigger LANGUAGE plpgsql AS $$
        BEGIN
            PERFORM nextval('selecao.recusas_do_documento_de_teste');
            RAISE EXCEPTION '{Recusa}';
        END $$;
        CREATE CONSTRAINT TRIGGER recusa_do_documento_de_teste AFTER INSERT ON selecao.documentos_do_resultado
            DEFERRABLE INITIALLY DEFERRED FOR EACH ROW WHEN (NEW.processo_seletivo_id = '{processoId}')
            EXECUTE FUNCTION selecao.recusa_do_documento_de_teste();
        """);

    // A sequência não volta atrás com a transação: conta as vezes em que a recusa foi de fato levantada.
    private async Task<long> RecusasDoBancoAsync()
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        return await escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>().Database
            .SqlQueryRaw<long>("SELECT CASE WHEN is_called THEN last_value ELSE 0 END AS \"Value\" FROM selecao.recusas_do_documento_de_teste")
            .SingleAsync();
    }

    private async Task ExecutarAsync(string comando)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        await banco.Database.OpenConnectionAsync();
        await CenarioDasPublicacoesComContexto.ExecutarAsync((NpgsqlConnection)banco.Database.GetDbConnection(), comando);
    }
}
