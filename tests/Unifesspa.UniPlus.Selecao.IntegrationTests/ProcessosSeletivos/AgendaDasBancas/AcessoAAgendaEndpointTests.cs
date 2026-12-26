namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AgendaDasBancas;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.Selecao.API.Authorization;
using Unifesspa.UniPlus.Selecao.API.Controllers;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Hosting;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;

using static AgendaPelaRotaDeTeste;

/// <summary>Quem entra em cada rota da agenda e o que recebe quem não entra.</summary>
[Collection(CascadingCollection.Name)]
public sealed class AcessoAAgendaEndpointTests(CascadingFixture fixture, ApisDaAgenda apis) : IClassFixture<ApisDaAgenda>
{
    private const string Links = "links";
    private static readonly string[] CamposDoTexto = ["type", "title", "detail", "code"];

    public static TheoryData<string> Leituras => new() { Resumo, Sessoes, SemSessao, Links };

    [Fact(DisplayName = "As consultas aceitam só as permissões que o contrato lhes dá")]
    public void Consultas_CadaAcao_DeclaraAsPermissoesAceitas()
    {
        PermissaoSelecao conduzir = PermissaoSelecao.SessoesDaBancaConduzir;
        PermissaoSelecao agendar = PermissaoSelecao.SessoesDaBancaAgendar;
        PermissaoSelecao consultar = PermissaoSelecao.SessoesDaBancaConsultar;

        Aceitas<AgendaDasBancasController>(nameof(AgendaDasBancasController.Resumir)).Should().Equal(conduzir, agendar, consultar);
        Aceitas<AgendaDasBancasController>(nameof(AgendaDasBancasController.Listar)).Should().Equal(conduzir, agendar, consultar);
        Aceitas<AgendaDasBancasController>(nameof(AgendaDasBancasController.ListarSemSessao)).Should().Equal(conduzir, agendar);
        Aceitas<AgendaDasBancasController>(nameof(AgendaDasBancasController.AbrirLinks)).Should().Equal(consultar);
    }

    [Fact(DisplayName = "As gravações aceitam só a permissão de conduzir e a de agendar, e informar os links, só a de conduzir")]
    public void Gravacoes_CadaAcao_DeclaraADeConduzirEADeAgendar()
    {
        PermissaoSelecao conduzir = PermissaoSelecao.SessoesDaBancaConduzir;
        PermissaoSelecao agendar = PermissaoSelecao.SessoesDaBancaAgendar;

        AcessoAAgendaDasBancas.PermissoesDeAgendar.Should().Equal(conduzir, agendar);
        Aceitas<SessoesDaBancaController>(nameof(SessoesDaBancaController.Agendar)).Should().Equal(conduzir, agendar);
        Aceitas<SessoesDaBancaController>(nameof(SessoesDaBancaController.Alterar)).Should().Equal(conduzir, agendar);
        Aceitas<SessoesDaBancaController>(nameof(SessoesDaBancaController.IncluirParticipantes)).Should().Equal(conduzir, agendar);
        Aceitas<SessoesDaBancaController>(nameof(SessoesDaBancaController.InformarLinks)).Should().Equal(conduzir);
    }

    [Fact(DisplayName = "Só a permissão própria registra a presença: a de conduzir e a de agendar não bastam")]
    public void RegistrarPresencas_DeclaraSoAPermissaoPropria() =>
        Aceitas<SessoesDaBancaController>(nameof(SessoesDaBancaController.RegistrarPresencas))
            .Should().Equal(PermissaoSelecao.SessoesDaBancaRegistrarPresenca);

    [Theory]
    [MemberData(nameof(Leituras))]
    public async Task Ler_SemIdentidade_Responde401(string rota)
    {
        await using AgendaPelaRotaDeTeste agenda = await CriarAsync(apis, fixture);

        using HttpResponseMessage resposta = await agenda.EnviarAsync(HttpMethod.Get, agenda.Rota(Caminho(rota)), autenticada: false);

        resposta.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Theory(DisplayName = "A permissão de agendar em outra unidade não vale na unidade da fase")]
    [MemberData(nameof(Leituras))]
    public async Task Ler_AgendaDeOutraUnidade_RespondeComoProcessoInexistente(string rota)
    {
        await using AgendaPelaRotaDeTeste agenda = await CriarAsync(apis, fixture);
        await agenda.ConcederNaUnidadeAsync(UnidadesDeTeste.Cga.OrigemId, PermissaoSelecao.SessoesDaBancaAgendar);

        await ConferirProcessoInexistenteAsync(agenda, rota);
    }

    [Fact(DisplayName = "Com a unidade das bancas declarada na etapa, a permissão nessa unidade agenda e vê a banca nas capacidades")]
    public async Task Agendar_PermissaoNaUnidadeDeclarada_GravaEVeABanca()
    {
        await using AgendaPelaRotaDeTeste agenda = await CriarComUnidadeDasBancasAsync(UnidadesDeTeste.Cga);
        await agenda.ConcederNaUnidadeAsync(UnidadesDeTeste.Cga.OrigemId, PermissaoSelecao.SessoesDaBancaAgendar, PermissaoSelecao.BancasIndicar);

        await agenda.AgendarAsync((await agenda.NovaConvocacaoAsync()).Id);

        (await agenda.BancasComSessoesAsync()).Should().ContainSingle()
            .Which.GetProperty("bancaId").GetGuid().Should().Be(agenda.Banca.BancaId);
    }

    [Fact(DisplayName = "Com a unidade das bancas declarada na etapa, a permissão só na unidade da fase recebe 404 e não vê a banca")]
    public async Task Agendar_PermissaoSoNaUnidadeDaFase_RespondeComoProcessoInexistente()
    {
        await using AgendaPelaRotaDeTeste agenda = await CriarComUnidadeDasBancasAsync(UnidadesDeTeste.Cga);
        await agenda.ConcederAsync(PermissaoSelecao.SessoesDaBancaAgendar);
        object pedido = agenda.PedidoDeSessao((await agenda.NovaConvocacaoAsync()).Id);

        await ConferirProcessoInexistenteAsync(agenda, Sessoes);
        using HttpResponseMessage gravacao = await agenda.GravarAsync(Sessoes, pedido);

        gravacao.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await agenda.BancasComSessoesAsync()).Should().BeEmpty();
    }

    [Theory(DisplayName = "A permissão de consultar sem designação vigente na banca não vale, nem a designação sem a permissão")]
    [MemberData(nameof(Leituras))]
    public async Task Ler_SoComPermissaoOuSoComDesignacao_RespondeComoProcessoInexistente(string rota)
    {
        await using AgendaPelaRotaDeTeste semDesignacao = await CriarAsync(apis, fixture);
        await semDesignacao.ConcederAsync(PermissaoSelecao.SessoesDaBancaConsultar);
        await using AgendaPelaRotaDeTeste semPermissao = await CriarAsync(apis, fixture);
        await semPermissao.DesignarAsync();

        await ConferirProcessoInexistenteAsync(semDesignacao, rota);
        await ConferirProcessoInexistenteAsync(semPermissao, rota);
    }

    [Fact(DisplayName = "Quem só consulta não vê quem está sem sessão nem grava")]
    public async Task QuemSoConsulta_NaoVeQuemEstaSemSessaoNemGrava()
    {
        await using AgendaPelaRotaDeTeste agenda = await CriarAsync(apis, fixture);
        await agenda.HabilitarParaConsultarAsync();
        Guid convocacao = (await agenda.NovaConvocacaoAsync()).Id;

        await ConferirProcessoInexistenteAsync(agenda, SemSessao);
        using HttpResponseMessage gravacao = await agenda.GravarAsync(Sessoes, agenda.PedidoDeSessao(convocacao));

        gravacao.StatusCode.Should().Be(HttpStatusCode.NotFound);
        gravacao.Headers.CacheControl!.NoStore.Should().BeTrue();
    }

    [Fact(DisplayName = "Quem só agenda pela unidade, sem estar na banca nem indicá-la, recebe 404 em todas as rotas da agenda")]
    public async Task RotasDaAgenda_SoComAPermissaoDeAgendar_RespondemComoProcessoInexistente()
    {
        await using AgendaPelaRotaDeTeste agenda = await CriarAsync(apis, fixture, porVideoconferencia: true);
        await agenda.ConcederAsync(PermissaoSelecao.SessoesDaBancaAgendar, PermissaoSelecao.BancasIndicar);
        Guid convocacao = (await agenda.NovaConvocacaoAsync()).Id;
        Guid sessao = await agenda.AgendarAsync(convocacao, porVideoconferencia: true);
        await EntrarQuemSoAgendaAsync(agenda);
        IReadOnlyList<(HttpMethod Metodo, string Caminho)> rotas = RotasDaAgenda(agenda, sessao);

        rotas.Should().HaveCountGreaterThanOrEqualTo(7);
        foreach ((HttpMethod metodo, string caminho) in rotas)
        {
            await ConferirRotaRecusadaAsync(agenda, metodo, caminho, convocacao);
        }

        (await agenda.BancasComSessoesAsync()).Should().BeEmpty();
    }

    private static async Task EntrarQuemSoAgendaAsync(AgendaPelaRotaDeTeste agenda)
    {
        agenda.EntrarOutraPessoa();
        await agenda.ConcederAsync(PermissaoSelecao.SessoesDaBancaAgendar);
    }

    private static async Task ConferirRotaRecusadaAsync(AgendaPelaRotaDeTeste agenda, HttpMethod metodo, string caminho, Guid convocacao)
    {
        using HttpResponseMessage resposta = await agenda.EnviarAsync(metodo, caminho, metodo == HttpMethod.Post ? agenda.PedidoDeSessao(convocacao) : null);

        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound, "{0} {1}", metodo, caminho);
        (await AssuncaoPelaRotaDeTeste.CorpoAsync(resposta)).GetProperty("code").GetString()
            .Should().Be("uniplus.selecao.processo_seletivo.nao_encontrado", "{0} {1}", metodo, caminho);
    }

    [Fact(DisplayName = "Quem só agenda, pela unidade ou por conduzir a banca, não abre os links das salas")]
    public async Task QuemSoAgendaOuConduz_NaoAbreOsLinks()
    {
        await using AgendaPelaRotaDeTeste agenda = await CriarAsync(apis, fixture, porVideoconferencia: true);
        await agenda.ConcederAsync(PermissaoSelecao.SessoesDaBancaAgendar, PermissaoSelecao.BancasIndicar);
        Guid sessao = await agenda.AgendarAsync((await agenda.NovaConvocacaoAsync()).Id, porVideoconferencia: true);
        await agenda.GravarLinksAsync(sessao);

        await ConferirLinksRecusadosAsync(agenda, sessao);
        agenda.EntrarOutraPessoa();
        await agenda.HabilitarParaConduzirAsync(FuncaoNaBanca.Presidencia);
        await ConferirLinksRecusadosAsync(agenda, sessao);
    }

    [Theory(DisplayName = "Quem está inscrito no processo é recusado, mesmo com as duas permissões e a designação")]
    [MemberData(nameof(Leituras))]
    public async Task Ler_PessoaInscritaNoProcesso_Responde403(string rota)
    {
        await using AgendaPelaRotaDeTeste agenda = await CriarAsync(apis, fixture);
        await agenda.ConcederAsync(PermissaoSelecao.SessoesDaBancaAgendar);
        await agenda.HabilitarParaConsultarAsync();
        await InscreverAsync(agenda);

        using HttpResponseMessage resposta = await agenda.ObterAsync(Caminho(rota));

        await ConferirImpedimentoAsync(resposta);
    }

    [Fact]
    public async Task Gravar_PessoaInscritaNoProcesso_Responde403AntesDeLerOCorpo()
    {
        await using AgendaPelaRotaDeTeste agenda = await CriarAsync(apis, fixture);
        await agenda.ConcederAsync(PermissaoSelecao.SessoesDaBancaAgendar);
        await InscreverAsync(agenda);

        using HttpResponseMessage resposta = await agenda.GravarAsync(Sessoes, "isto não é o corpo do pedido");

        await ConferirImpedimentoAsync(resposta);
    }

    private static async Task ConferirLinksRecusadosAsync(AgendaPelaRotaDeTeste agenda, Guid sessao)
    {
        using HttpResponseMessage resposta = await agenda.ObterAsync($"{Sessoes}/{sessao}/links");

        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await resposta.Content.ReadAsStringAsync()).Should().NotContain("example.org");
    }

    internal static string Caminho(string rota) => rota == Links ? $"{Sessoes}/{Guid.CreateVersion7()}/links" : rota;

    // A fase continua na unidade dela; a versão vigente passa a declarar, na etapa, a unidade informada para as bancas.
    private async Task<AgendaPelaRotaDeTeste> CriarComUnidadeDasBancasAsync(UnidadeResponsavelSnapshot unidade)
    {
        AgendaPelaRotaDeTeste agenda = await CriarAsync(apis, fixture);
        await ProcessoComUnidadeDasBancas.DeclararUnidadeDasBancasAsync(agenda.Cenario.Contexto, agenda.Cenario.ProcessoId, unidade);
        return agenda;
    }

    private static async Task InscreverAsync(AgendaPelaRotaDeTeste agenda)
    {
        InscricaoRecord inscricao = ApoioDaUnidadeDaFaseNaVersaoVigente.InscricaoSubmetida(agenda.Cenario.ProcessoId, DateTimeOffset.UtcNow);
        (inscricao.EmissorToken, inscricao.ContaId) = (TestAuthHandler.DefaultIssuer, agenda.Conta);
        agenda.Cenario.Contexto.Add(inscricao);
        await agenda.Cenario.Contexto.SaveChangesAsync();
    }

    private static async Task ConferirImpedimentoAsync(HttpResponseMessage resposta)
    {
        resposta.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        resposta.Headers.CacheControl!.NoStore.Should().BeTrue();
        (await AssuncaoPelaRotaDeTeste.CorpoAsync(resposta)).GetProperty("code").GetString().Should().Be("uniplus.auth.impedido_por_inscricao_no_processo");
    }

    // Compara com a resposta do processo que não existe, para que nada na recusa diga a quem não tem acesso que a banca existe.
    private static async Task ConferirProcessoInexistenteAsync(AgendaPelaRotaDeTeste agenda, string rota)
    {
        using HttpResponseMessage resposta = await agenda.ObterAsync(Caminho(rota));
        using HttpResponseMessage inexistente = await agenda.EnviarAsync(HttpMethod.Get, agenda.Rota(Caminho(rota), Guid.CreateVersion7()));

        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
        resposta.Headers.CacheControl!.NoStore.Should().BeTrue();
        TextoDaRecusa(await AssuncaoPelaRotaDeTeste.CorpoAsync(resposta))
            .Should().Equal(TextoDaRecusa(await AssuncaoPelaRotaDeTeste.CorpoAsync(inexistente)));
    }

    // Todas as rotas dos controllers da agenda e todas as que levam o filtro dela, lidas do aplicativo.
    private static IReadOnlyList<(HttpMethod Metodo, string Caminho)> RotasDaAgenda(AgendaPelaRotaDeTeste agenda, Guid sessao) =>
    [
        .. from rota in agenda.Servicos.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
           let acao = rota.Metadata.GetMetadata<ControllerActionDescriptor>()
           where acao is not null && (acao.ControllerTypeInfo.AsType() == typeof(AgendaDasBancasController)
               || acao.ControllerTypeInfo.AsType() == typeof(SessoesDaBancaController)
               || acao.FilterDescriptors.Any(static filtro => filtro.Filter is ExigeAgendaDasBancasAttribute))
           from metodo in rota.Metadata.GetMetadata<HttpMethodMetadata>()!.HttpMethods
           select (new HttpMethod(metodo), Preencher(rota.RoutePattern.RawText!, agenda, sessao)),
    ];

    private static string Preencher(string padrao, AgendaPelaRotaDeTeste agenda, Guid sessao)
    {
        string banca = agenda.Rota(string.Empty).TrimEnd('/');
        int depoisDaBanca = padrao.IndexOf("{bancaId:guid}", StringComparison.Ordinal) + "{bancaId:guid}".Length;
        return banca + padrao[depoisDaBanca..].Replace("{sessaoId:guid}", sessao.ToString(), StringComparison.Ordinal);
    }

    // O que vale é o filtro que o MVC montou para a ação.
    private IReadOnlyList<PermissaoSelecao> Aceitas<TController>(string acao)
    {
        using HttpClient _ = fixture.Factory.CreateClient();
        return AcoesDosControllers.Obter(fixture.Factory.Services.GetRequiredService<EndpointDataSource>())
            .Where(descritor => descritor.ControllerTypeInfo == typeof(TController) && descritor.ActionName == acao)
            .SelectMany(static descritor => descritor.FilterDescriptors)
            .Select(static filtro => filtro.Filter).OfType<ExigeAgendaDasBancasAttribute>().Single().Permissoes;
    }

    private static string?[] TextoDaRecusa(JsonElement corpo) => [.. CamposDoTexto.Select(campo => corpo.GetProperty(campo).GetString())];
}
