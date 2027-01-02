namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Time.Testing;

using Npgsql;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.Recursos;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.PublicacoesComContexto;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;
using Unifesspa.UniPlus.Verificador.Contratos;

using Wolverine;

using ICommandBus = Unifesspa.UniPlus.Application.Abstractions.Messaging.ICommandBus;

/// <summary>
/// O PSR com o resultado preliminar da classificação publicado, o prazo de recurso aberto e a inscrição da candidata enviada. As
/// requisições passam pela API inteira, com o edital publicado sem a homologação das inscrições; só o relógio é trocado.
/// </summary>
internal sealed class CenarioDoRecursoPeloEndpoint : IAsyncDisposable
{
    private readonly WebApplicationFactory<HostAssemblyMarker> _host;
    private readonly HttpClient _cliente;
    private (PrazoDeRecurso Prazo, InscricaoDoRecurso Inscricao)? _preparado;

    private CenarioDoRecursoPeloEndpoint(WebApplicationFactory<HostAssemblyMarker> host, FakeTimeProvider relogio)
    {
        _host = host;
        Relogio = relogio;
        _cliente = host.CreateClient();
    }

    internal FakeTimeProvider Relogio { get; }

    internal Guid ProcessoId { get; private set; }

    /// <summary>A banca de recursos do resultado final no edital deste processo.</summary>
    internal Guid BancaDeRecursosId { get; } = Guid.CreateVersion7();

    internal Guid PrazoId => Preparado.Prazo.Id;

    /// <summary>A versão do edital que abriu o prazo.</summary>
    internal Guid VersaoDoPrazoId => Preparado.Prazo.VersaoConfiguracaoId;

    internal string Conexao { get; private set; } = string.Empty;

    internal string DocumentosDoRecurso => $"{Recursos}/{PrazoId}/documentos";

    internal string DocumentosDaInscricao => $"{Inscricao}/documentos";

    /// <summary>O servidor deste cenário, que consome a mesma fila que o da coleção.</summary>
    internal IHost Servidor => _host.Services.GetRequiredService<IHost>();

    private (PrazoDeRecurso Prazo, InscricaoDoRecurso Inscricao) Preparado =>
        _preparado ?? throw new InvalidOperationException("O cenário ainda não foi preparado.");

    private string Inscricao => $"/api/selecao/processos-seletivos/{ProcessoId}/inscricao";

    internal string Recursos => $"{Inscricao}/recursos";

    /// <summary>
    /// Prepara o cenário; <paramref name="ajustarOEdital"/> muda o edital antes de ele ser gravado.
    /// </summary>
    internal static async Task<CenarioDoRecursoPeloEndpoint> CriarAsync(CascadingFixture fixture, Func<byte[], byte[]>? ajustarOEdital = null)
    {
        FakeTimeProvider relogio = new(RecursoContraAClassificacaoDoPsr.PublicadoEm.AddHours(1));
        CenarioDoRecursoPeloEndpoint cenario = new(
            fixture.Factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
                services.TrocarServicoDeTeste(ServiceDescriptor.Singleton<TimeProvider>(relogio)))), relogio);
        await cenario.PrepararAsync(ajustarOEdital);

        return cenario;
    }

    internal Task<HttpResponseMessage> ApresentarAsync(RecursoRequest pedido, string? chave = null) =>
        InscricaoPelaBordaDeTeste.EnviarAsync(_cliente, HttpMethod.Post, $"{Recursos}/{PrazoId}", "recibo-do-recurso", pedido, null, chave);

    internal Task<HttpResponseMessage> AlterarAsync(RecursoRequest pedido, string? etag) =>
        InscricaoPelaBordaDeTeste.EnviarAsync(_cliente, HttpMethod.Put, $"{Recursos}/{PrazoId}", "recibo-do-recurso", pedido, etag, null);

    internal Task<HttpResponseMessage> ListarAsync() => ConsultarAsync(Recursos, "recursos-da-inscricao");

    internal Task<HttpResponseMessage> ObterAsync() => ConsultarAsync($"{Recursos}/{PrazoId}", "recurso");

    internal Task<HttpResponseMessage> ObterFormularioAsync() => ConsultarAsync($"{Recursos}/{PrazoId}/formulario", "formulario-do-recurso");

    internal Task<HttpResponseMessage> ListarVersoesAsync() => ConsultarAsync($"{Recursos}/{PrazoId}/versoes", "versoes-do-recurso");

    internal Task<HttpResponseMessage> ObterComprovanteAsync(int versao) =>
        ConsultarAsync($"{Recursos}/{PrazoId}/versoes/{versao}", "comprovante-do-recurso");

    internal Task<HttpResponseMessage> PedirAsync(HttpMethod metodo, string rota, string recurso, object? corpo = null) =>
        InscricaoPelaBordaDeTeste.EnviarAsync(_cliente, metodo, rota, recurso, corpo, null, null);

    /// <summary>Grava o recurso sem passar pela API, e por isso sem publicar a mensagem que abre o julgamento.</summary>
    internal async Task<RecursoApresentado> GravarSemPublicarAsync(string texto = CenarioDoRecursoGravado.Texto)
    {
        RecursoApresentado recurso = RecursoApresentado.Criar(
            Preparado.Prazo, Preparado.Inscricao,
            CenarioDoRecursoGravado.Envio(texto, RecursoContraAClassificacaoDoPsr.DecisaoDaClassificacao), Relogio.GetUtcNow());
        await using AsyncServiceScope escopo = _host.Services.CreateAsyncScope();
        await escopo.ServiceProvider.GetRequiredService<IRecursosApresentados>().AdicionarAsync(recurso);
        await escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>().SaveChangesAsync();
        return recurso;
    }

    /// <summary>Uma execução da rotina dos recursos sem julgamento, no relógio deste cenário.</summary>
    /// <returns>Quantos recursos foram enviados de novo.</returns>
    internal async Task<int> RepublicarSemJulgamentoAsync()
    {
        await using AsyncServiceScope escopo = _host.Services.CreateAsyncScope();
        Result<int> enviados = await escopo.ServiceProvider.GetRequiredService<ICommandBus>().Send(new RepublicarRecursosSemJulgamentoCommand());
        return enviados.Value;
    }

    /// <summary>A mesma consulta do recurso, feita por outra pessoa autenticada.</summary>
    internal Task<HttpResponseMessage> ObterComoOutraPessoaAsync() =>
        PedirComoOutraPessoaAsync(HttpMethod.Get, $"{Recursos}/{PrazoId}", "recurso");

    internal async Task<HttpResponseMessage> PedirComoOutraPessoaAsync(HttpMethod metodo, string rota, string recurso, object? corpo = null)
    {
        using HttpRequestMessage pedido = new(metodo, new Uri(rota, UriKind.Relative));
        InscricaoPelaBordaDeTeste.PrepararRequest(pedido, recurso);
        InscricaoPelaBordaDeTeste.AdicionarCorpoEPrecondicoes(pedido, corpo, ifMatch: null, metodo, chave: null);
        pedido.Headers.Remove(TestAuthHandler.CpfHeader);
        pedido.Headers.Remove(TestAuthHandler.UserIdHeader);
        pedido.Headers.Add(TestAuthHandler.CpfHeader, PersonasDeTeste.KevinCarvalho.Valor);
        pedido.Headers.Add(TestAuthHandler.UserIdHeader, "outra-conta");

        return await _cliente.SendAsync(pedido);
    }

    /// <summary>Executa a leitura ou a gravação direto no banco do cenário, em escopo próprio.</summary>
    internal async Task<T> NoBancoAsync<T>(Func<UniPlusDbContext, Task<T>> executar)
    {
        await using AsyncServiceScope escopo = _host.Services.CreateAsyncScope();
        return await executar(escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>());
    }

    /// <summary>Entrega o resultado do verificador pela fila de resultados, como ele o publica.</summary>
    internal async Task ReceberResultadoDaVerificacaoAsync(ResultadoDaVerificacaoDeArquivo resultado)
    {
        await using AsyncServiceScope escopo = _host.Services.CreateAsyncScope();
        await escopo.ServiceProvider.GetRequiredService<IMessageBus>().EndpointFor(FilasDaVerificacao.Resultados).SendAsync(resultado);
    }

    internal static async Task<JsonElement> LerAsync(HttpResponseMessage resposta, HttpStatusCode esperado)
    {
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(esperado, corpo);

        return JsonDocument.Parse(corpo).RootElement.Clone();
    }

    public async ValueTask DisposeAsync()
    {
        _cliente.Dispose();
        await _host.DisposeAsync();
    }

    private Task<HttpResponseMessage> ConsultarAsync(string rota, string recurso) =>
        InscricaoPelaBordaDeTeste.EnviarAsync(_cliente, HttpMethod.Get, rota, recurso, null, null, null);

    private async Task PrepararAsync(Func<byte[], byte[]>? ajustarOEdital)
    {
        CenarioDasPublicacoesComContexto processo = new();
        ProcessoId = processo.Processo;
        await using AsyncServiceScope escopo = _host.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        Conexao = banco.Database.GetConnectionString()!;
        await GravarOProcessoComABancaAsync(processo);
        PrazoDeRecurso prazo = PublicarOPreliminar(banco, processo, ajustarOEdital);
        _preparado = (prazo, await EnviarAInscricaoAsync(escopo.ServiceProvider));
        await banco.SaveChangesAsync();
    }

    private async Task GravarOProcessoComABancaAsync(CenarioDasPublicacoesComContexto processo)
    {
        await using NpgsqlConnection conexao = new(Conexao);
        await conexao.OpenAsync();
        await processo.PrepararOProcessoAsync(conexao);
        await CenarioDasPublicacoesComContexto.ExecutarAsync(conexao, processo.InserirBancaRetirada(BancaDeRecursosId));
    }

    private PrazoDeRecurso PublicarOPreliminar(
        UniPlusDbContext banco, CenarioDasPublicacoesComContexto processo, Func<byte[], byte[]>? ajustarOEdital)
    {
        byte[] comABanca = RecursoContraAClassificacaoDoPsr.ComBancasDeRecurso(
            RecursoContraAClassificacaoDoPsr.SemHomologacao(EditalEmVigorDeTeste.PublicadoEmProducao()), BancaDeRecursosId);
        VersaoConfiguracao edital = RecursoContraAClassificacaoDoPsr.Edital(processo.Processo, ajustarOEdital?.Invoke(comABanca) ?? comABanca);
        AtoDoProcesso ato = RecursoContraAClassificacaoDoPsr.ResultadoPreliminar(edital, processo.Documento);
        PrazoDeRecurso prazo = RecursoContraAClassificacaoDoPsr.Prazo(ato, edital);
        banco.AddRange(edital, ato, prazo);

        return prazo;
    }

    private async Task<InscricaoDoRecurso> EnviarAInscricaoAsync(IServiceProvider servicos)
    {
        Inscricao inscricao = CenarioDaInscricaoGravada.NovaInscricao(
            PersonasDeTeste.FernandaDrumond, ProcessoId, InscricaoPelaBordaDeTeste.Dono);
        string numero = Guid.NewGuid().ToString("N")[..12];
        ComprovanteInscricao comprovante = CenarioDaInscricaoGravada.Enviar(inscricao, numero).ValorEsperado();
        await servicos.GetRequiredService<IInscricaoRepository>().AdicionarAsync(inscricao);
        await servicos.GetRequiredService<IComprovanteDaInscricaoRepository>().AdicionarComprovanteAsync(comprovante);

        return new(inscricao.Id, numero, comprovante.Id);
    }
}
