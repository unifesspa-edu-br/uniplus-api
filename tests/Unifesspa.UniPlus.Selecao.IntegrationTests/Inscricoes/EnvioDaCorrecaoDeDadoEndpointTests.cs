namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.ProcessosDeInscricaoDeTeste;

[Collection(CascadingCollection.Name)]
public sealed class EnvioDaCorrecaoDeDadoEndpointTests(CascadingFixture fixture)
{
    private const string Campo = "APELIDO_TESTE";
    private const string Original = "resposta inicial";
    private const string Alteracao = "resposta alterada";
    private readonly FakeTimeProvider _relogio = new(CenarioDeInscricaoPublicada.DentroDoPeriodo.GetUtcNow());

    [Fact]
    public async Task Put_InscricaoEnviada_RecusaESemAlteracoes()
    {
        await using WebApplicationFactory<HostAssemblyMarker> host = CriarHost();
        using HttpClient cliente = host.CreateClient();
        ProcessoSeletivo processo = ProcessoComCampoOpcional();
        await PublicarAsync(processo);
        JsonElement inicio = await InscricaoPelaBordaDeTeste.IniciarAsync(cliente, processo.Id);
        await EnviarAsync(cliente, processo, inicio, Original, 1);
        JsonElement enviada = await InscricaoPelaBordaDeTeste.LerAsync(cliente, processo.Id);
        await ConferirPutRecusadoAsync(cliente, processo, enviada);
        JsonElement depois = await InscricaoPelaBordaDeTeste.LerAsync(cliente, processo.Id);
        JsonElement.DeepEquals(depois, enviada).Should().BeTrue();
        await ConferirBancoAsync(host, inicio.GetProperty("id").GetGuid(), null);
    }

    [Fact]
    public async Task Enviar_DadoAlteradoNoCorpo_GravaNovoComprovanteSemCorrecao()
    {
        await using WebApplicationFactory<HostAssemblyMarker> host = CriarHost();
        using HttpClient cliente = host.CreateClient();
        ProcessoSeletivo processo = ProcessoComCampoOpcional();
        await PublicarAsync(processo);
        JsonElement inicio = await InscricaoPelaBordaDeTeste.IniciarAsync(cliente, processo.Id);
        await EnviarAsync(cliente, processo, inicio, Original, 1);
        JsonElement enviada = await InscricaoPelaBordaDeTeste.LerAsync(cliente, processo.Id);
        _relogio.Advance(TimeSpan.FromSeconds(1));
        await EnviarAsync(cliente, processo, enviada, Alteracao, 2);
        await ConferirBancoAsync(host, inicio.GetProperty("id").GetGuid(), Alteracao);
    }

    [Fact]
    public async Task Enviar_CorrecaoAntigaDeDado_IgnoraConteudoEExcluiCorrecao()
    {
        await using WebApplicationFactory<HostAssemblyMarker> host = CriarHost();
        using HttpClient cliente = host.CreateClient();
        ProcessoSeletivo processo = ProcessoComCampoOpcional();
        await PublicarAsync(processo);
        JsonElement inicio = await InscricaoPelaBordaDeTeste.IniciarAsync(cliente, processo.Id);
        await EnviarAsync(cliente, processo, inicio, Original, 1);
        await GravarCorrecaoAntigaAsync(host, processo.Id);
        JsonElement enviada = await InscricaoPelaBordaDeTeste.LerAsync(cliente, processo.Id);
        enviada.GetProperty("formulario").GetProperty("respostas").GetProperty(Campo).GetString().Should().Be(Original);
        _relogio.Advance(TimeSpan.FromSeconds(1));
        await EnviarAsync(cliente, processo, enviada, Alteracao, 2);
        await ConferirBancoAsync(host, inicio.GetProperty("id").GetGuid(), Alteracao);
    }

    private static async Task GravarCorrecaoAntigaAsync(WebApplicationFactory<HostAssemblyMarker> host, Guid processoId)
    {
        await using AsyncServiceScope escopo = host.Services.CreateAsyncScope();
        IConsultasDaInscricaoDoDono consultas = escopo.ServiceProvider.GetRequiredService<IConsultasDaInscricaoDoDono>();
        DonoDaInscricao dono = (await consultas.ObterDonoDaAtivaPorProcessoECpfAsync(processoId, PersonasDeTeste.FernandaDrumond))!;
        Inscricao inscricao = (await consultas.ObterPorIdECpfEContaAsync(dono.InscricaoId, PersonasDeTeste.FernandaDrumond, dono.ContaId))!;
        FormularioDaInscricao formulario = inscricao.Formulario;
        Dictionary<string, JsonElement> respostas = new(formulario.Preenchimento.Respostas) { [Campo] = JsonSerializer.SerializeToElement("correcao antiga") };
        FormularioDaInscricao antigo = FormularioDaInscricao.Reidratar(formulario.VersaoFormularioId, formulario.Preenchimento.ComRespostas(respostas),
            formulario.Derivados, formulario.DefinicoesDasRespostas, formulario.FormulariosDasRespostas);
        ICorrecaoPendenteRepository repositorio = escopo.ServiceProvider.GetRequiredService<ICorrecaoPendenteRepository>();
        CorrecoesDaInscricao correcoes = await repositorio.ObterDaInscricaoAsync(inscricao.Id);
        correcoes.DoFormulario(formulario.FormulariosDasRespostas.FormularioDoDado(Campo)!, antigo);
        await repositorio.GravarAsync(correcoes);
        await escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>().SaveChangesAsync();
        (await repositorio.ObterDaInscricaoAsync(inscricao.Id)).Todas.Single().Formulario.Preenchimento.Respostas[Campo].GetString().Should().Be("correcao antiga");
    }

    private static ProcessoSeletivo ProcessoComCampoOpcional()
    {
        DadoColetado campo = DadoColetadoDeTeste.Coletando(Campo, 1).ComRotulo("Apelido")
            .DeTexto("LIVRE").ComObrigatoriedade(Obrigatoriedade.Nunca).Construir();
        ProcessoSeletivo processo = NovoProcessoDeInscricao(nameof(EnvioDaCorrecaoDeDadoEndpointTests), camposAdicionais: [campo]);
        DefinirComposicaoFamiliarOpcional(processo, [campo]);
        return processo;
    }

    private WebApplicationFactory<HostAssemblyMarker> CriarHost() => fixture.Factory.WithWebHostBuilder(builder =>
        builder.ConfigureTestServices(services =>
        {
            services.TrocarServicoDeTeste(ServiceDescriptor.Singleton<TimeProvider>(_relogio));
            services.TrocarServicoDeTeste(ServiceDescriptor.Singleton<IConferenciaEnderecoGeo>(CenarioDeInscricaoPublicada.GeoQueConfirma()));
        }));

    private async Task PublicarAsync(ProcessoSeletivo processo)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        await PublicacaoDoProcessoDeTeste.PublicarEDivulgarAsync(db, processo, relogio: CenarioDeInscricaoPublicada.DentroDoPeriodo);
    }

    private static InscricaoRequest Pedido(ProcessoSeletivo processo, string valor) =>
        CenarioDeInscricaoPublicada.PedidoDeEnvio(processo, new Dictionary<string, JsonElement> { [Campo] = JsonSerializer.SerializeToElement(valor) });

    private static async Task EnviarAsync(HttpClient cliente, ProcessoSeletivo processo, JsonElement leitura, string valor, int numero)
    {
        using HttpResponseMessage envio = await InscricaoPelaBordaDeTeste.EnviarAsync(cliente, HttpMethod.Post,
            $"/api/selecao/processos-seletivos/{processo.Id}/inscricao/envio", "recibo-da-inscricao",
            Pedido(processo, valor), leitura.GetProperty("eTag").GetString(), null);
        envio.StatusCode.Should().Be(HttpStatusCode.OK, await envio.Content.ReadAsStringAsync());
        JsonElement recibo = await envio.Content.ReadFromJsonAsync<JsonElement>();
        recibo.GetProperty("numeroDoComprovante").GetInt32().Should().Be(numero);
    }

    private static async Task ConferirPutRecusadoAsync(HttpClient cliente, ProcessoSeletivo processo, JsonElement leitura)
    {
        InscricaoRequest pedido = new(Respostas: new Dictionary<string, JsonElement> { [Campo] = JsonSerializer.SerializeToElement(Alteracao) });
        using HttpResponseMessage resposta = await InscricaoPelaBordaDeTeste.EnviarAsync(cliente, HttpMethod.Put,
            $"/api/selecao/processos-seletivos/{processo.Id}/inscricao", "inscricao", pedido, leitura.GetProperty("eTag").GetString(), null);
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, await resposta.Content.ReadAsStringAsync());
        JsonElement problema = await resposta.Content.ReadFromJsonAsync<JsonElement>();
        problema.GetProperty("code").GetString().Should().Be("uniplus.selecao.inscricao.rascunho_so_antes_do_envio");
    }

    private static async Task ConferirBancoAsync(WebApplicationFactory<HostAssemblyMarker> host, Guid inscricao, string? segundo)
    {
        await using AsyncServiceScope escopo = host.Services.CreateAsyncScope();
        IComprovanteDaInscricaoRepository comprovantes = escopo.ServiceProvider.GetRequiredService<IComprovanteDaInscricaoRepository>();
        ICorrecaoPendenteRepository correcoes = escopo.ServiceProvider.GetRequiredService<ICorrecaoPendenteRepository>();
        (await comprovantes.ObterComprovanteAsync(inscricao, 1))!.Comprovante.Respostas[Campo].GetString().Should().Be(Original);
        ComprovanteNaPosicao? comprovante = await comprovantes.ObterComprovanteAsync(inscricao, 2);
        if (segundo is null) comprovante.Should().BeNull();
        else comprovante!.Comprovante.Respostas[Campo].GetString().Should().Be(segundo);
        (await correcoes.ObterDaInscricaoAsync(inscricao)).Todas.Should().BeEmpty();
    }
}
