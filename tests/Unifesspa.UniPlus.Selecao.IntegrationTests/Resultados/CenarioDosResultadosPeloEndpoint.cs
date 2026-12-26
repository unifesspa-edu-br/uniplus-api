namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Resultados;

using System.Net;
using System.Text.Json;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Npgsql;

using NSubstitute;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.PublicacoesComContexto;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// O PSR com a inscrição da candidata enviada e, quando o teste publica, o resultado preliminar da classificação com o prazo de
/// recurso. As requisições passam pela API inteira; só o cálculo ligado à publicação é simulado.
/// </summary>
internal sealed class CenarioDosResultadosPeloEndpoint : IAsyncDisposable
{
    private readonly WebApplicationFactory<HostAssemblyMarker> _host;
    private readonly HttpClient _cliente;

    private CenarioDosResultadosPeloEndpoint(WebApplicationFactory<HostAssemblyMarker> host, IResultadoDaPessoaNaClassificacao calculo)
    {
        _host = host;
        Calculo = calculo;
        _cliente = host.CreateClient();
    }

    internal IResultadoDaPessoaNaClassificacao Calculo { get; }

    internal Guid ProcessoId { get; private set; }

    internal Guid InscricaoId { get; private set; }

    internal Guid AtoId { get; private set; }

    internal Guid PrazoId { get; private set; }

    private string Resultados => $"/api/selecao/processos-seletivos/{ProcessoId}/inscricao/resultados";

    internal static async Task<CenarioDosResultadosPeloEndpoint> CriarAsync(CascadingFixture fixture, bool comPreliminar)
    {
        IResultadoDaPessoaNaClassificacao calculo = Substitute.For<IResultadoDaPessoaNaClassificacao>();
        CenarioDosResultadosPeloEndpoint cenario = new(
            fixture.Factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(
                services => services.TrocarServicoDeTeste(ServiceDescriptor.Singleton(calculo)))),
            calculo);
        await cenario.PrepararAsync(comPreliminar);

        return cenario;
    }

    internal Task<HttpResponseMessage> ListarAsync() =>
        InscricaoPelaBordaDeTeste.EnviarAsync(_cliente, HttpMethod.Get, Resultados, "resultados-da-inscricao", null, null, null);

    internal async Task<HttpResponseMessage> ListarComoOutraPessoaAsync()
    {
        using HttpRequestMessage pedido = new(HttpMethod.Get, new Uri(Resultados, UriKind.Relative));
        InscricaoPelaBordaDeTeste.PrepararRequest(pedido, "resultados-da-inscricao");
        pedido.Headers.Remove(TestAuthHandler.CpfHeader);
        pedido.Headers.Remove(TestAuthHandler.UserIdHeader);
        pedido.Headers.Add(TestAuthHandler.CpfHeader, PersonasDeTeste.KevinCarvalho.Valor);
        pedido.Headers.Add(TestAuthHandler.UserIdHeader, "outra-conta");

        return await _cliente.SendAsync(pedido);
    }

    internal async Task<JsonElement> LerListaAsync()
    {
        using HttpResponseMessage resposta = await ListarAsync();
        return await CenarioDoRecursoPeloEndpoint.LerAsync(resposta, HttpStatusCode.OK);
    }

    /// <summary>O cálculo diz que a inscrição foi classificada na primeira modalidade da primeira oferta do edital.</summary>
    internal async Task ClassificarAsync()
    {
        await using AsyncServiceScope escopo = _host.Services.CreateAsyncScope();
        VersaoConfiguracao versao = await escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>()
            .VersoesConfiguracao.SingleAsync(item => item.ProcessoSeletivoId == ProcessoId);
        ConfiguracaoDistribuicaoVagas oferta = new EnvelopeCodec().Reidratar(versao).Value!.Configuracao.Vagas.DistribuicaoVagas[0];
        ResultadoDaPessoaNoCurso noCurso = new(1, oferta.OfertaCursoOrigemId, SituacaoNoCurso.Classificada, oferta.Modalidades.First().Codigo);
        Calculo.ObterAsync(ProcessoId, AtoId, InscricaoId, Arg.Any<CancellationToken>())
            .Returns(new ResultadoDaPessoaNaClassificacao(versao.Id, [noCurso], Parecer: null, Sentido: null));
    }

    public async ValueTask DisposeAsync()
    {
        _cliente.Dispose();
        await _host.DisposeAsync();
    }

    private async Task PrepararAsync(bool comPreliminar)
    {
        CenarioDasPublicacoesComContexto processo = new();
        ProcessoId = processo.Processo;
        await using AsyncServiceScope escopo = _host.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        await using (NpgsqlConnection conexao = new(banco.Database.GetConnectionString()))
        {
            await conexao.OpenAsync();
            await processo.PrepararOProcessoAsync(conexao);
        }

        PublicarOEdital(banco, processo, comPreliminar);
        await EnviarAInscricaoAsync(escopo.ServiceProvider);
        await banco.SaveChangesAsync();
    }

    private void PublicarOEdital(UniPlusDbContext banco, CenarioDasPublicacoesComContexto processo, bool comPreliminar)
    {
        byte[] publicado = File.ReadAllBytes(Path.Join(
            AppContext.BaseDirectory, "Canonicalization", "Fixtures", "historicos-prd", "psr-publicado-em-producao.envelope.json"));
        VersaoConfiguracao edital = RecursoContraAClassificacaoDoPsr.Edital(processo.Processo, publicado);
        banco.Add(edital);
        if (!comPreliminar)
        {
            return;
        }

        AtoDoProcesso ato = RecursoContraAClassificacaoDoPsr.ResultadoPreliminar(edital, processo.Documento);
        PrazoDeRecurso prazo = RecursoContraAClassificacaoDoPsr.Prazo(ato, edital);
        banco.AddRange(ato, prazo);
        (AtoId, PrazoId) = (ato.Id, prazo.Id);
    }

    private async Task EnviarAInscricaoAsync(IServiceProvider servicos)
    {
        Inscricao inscricao = CenarioDaInscricaoGravada.NovaInscricao(
            PersonasDeTeste.FernandaDrumond, ProcessoId, InscricaoPelaBordaDeTeste.Dono);
        ComprovanteInscricao comprovante = CenarioDaInscricaoGravada.Enviar(inscricao, Guid.NewGuid().ToString("N")[..12]).Value!;
        await servicos.GetRequiredService<IInscricaoRepository>().AdicionarAsync(inscricao);
        await servicos.GetRequiredService<IComprovanteDaInscricaoRepository>().AdicionarComprovanteAsync(comprovante);
        InscricaoId = inscricao.Id;
    }
}
