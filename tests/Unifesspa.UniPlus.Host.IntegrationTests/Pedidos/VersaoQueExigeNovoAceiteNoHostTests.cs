namespace Unifesspa.UniPlus.Host.IntegrationTests.Pedidos;

using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Autorizacao.Domain.Entities;
using Unifesspa.UniPlus.Autorizacao.Domain.Enums;
using Unifesspa.UniPlus.Host.IntegrationTests.Instalacao;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;

[Collection(MonolitoDaInstalacaoCollection.Name)]
public sealed class VersaoQueExigeNovoAceiteNoHostTests(MonolitoDaInstalacaoFixture fixture) : TermoNoHostTestBase(fixture)
{
    private const string Campo = "exigeNovoAceiteDeQuemJaTemAcesso";
    private static readonly Persona Fernanda = new("fernanda.drumond", "Fernanda Laura Nicole Drumond", "fernanda.drumond@uniplus-test.local");

    [Fact]
    public async Task Publicar_SemDeclaracao_RecusaSemGravar()
    {
        using HttpClient diogo = await PublicadorAsync();
        int antes = await ContarVersoesAsync();
        using HttpResponseMessage resposta = await EnviarAsync(diogo, HttpMethod.Post, $"{RotaDoTermo}/versoes",
            new { texto = TermoNoHostDeTeste.Texto("segunda"), ato = TermoNoHostDeTeste.Ato, versaoVigenteEsperadaId = Vigente!.Id });
        await ConferirErroDeCampoAsync(resposta, "uniplus.validacao.obrigatorio");
        (await ContarVersoesAsync()).Should().Be(antes);
    }

    [Fact]
    public async Task Publicar_PrimeiraSemExigir_RecusaSemGravar()
    {
        using HttpClient diogo = await PublicadorAsync();
        await TermoNoHostDeTeste.ReiniciarAsync(Fixture.Factory.Services);
        using HttpResponseMessage resposta = await PublicarAsync(diogo, "primeira", null, false);
        await ConferirErroDeCampoAsync(resposta, "uniplus.validacao.regra");
        (await ContarVersoesAsync()).Should().Be(0);
    }

    [Fact]
    public async Task Publicar_Exigente_BloqueiaAteNovoAceiteSemRevogar()
    {
        using HttpClient diogo = await PublicadorAsync();
        Guid concessao = await ConcessoesDeTeste.ConcederGovernancaAsync(Fixture.Factory.Services, Fernanda.ContaId.ToString(), TipoDeGovernanca.GestorDeAcessos, Fernanda.Email);
        using HttpClient fernanda = Cliente(Fernanda);
        await AceitesNoHostDeTeste.RegistrarSePendenteAsync(fernanda);
        await PublicarPeloGestorAsync(diogo, true);
        await ConferirBloqueioSemDadosAsync(fernanda);
        (await ConcessoesAsync(Fernanda, PerfisDeSistema.GestorDeAcessosId)).Single().EstaAtiva(DateTimeOffset.UtcNow).Should().BeTrue();
        await AceitesNoHostDeTeste.RegistrarSePendenteAsync(diogo);
        await ConferirRecusaDeRevogacaoAsync(diogo, concessao, "uniplus.autorizacao.concessao.minimo_de_gestores");
        await AceitesNoHostDeTeste.RegistrarSePendenteAsync(fernanda);
        (await fernanda.GetAsync("/api/autorizacao/concessoes")).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Publicar_Exigente_GestoraPendenteContaParaOMinimo()
    {
        using HttpClient diogo = await PublicadorAsync();
        await ConcessoesDeTeste.ConcederGovernancaAsync(Fixture.Factory.Services, Fernanda.ContaId.ToString(), TipoDeGovernanca.GestorDeAcessos, Fernanda.Email);
        Guid isabella = await ConcessoesDeTeste.ConcederGovernancaAsync(Fixture.Factory.Services, Isabella.ContaId.ToString(), TipoDeGovernanca.GestorDeAcessos, Isabella.Email);
        using HttpClient fernanda = Cliente(Fernanda);
        await AceitesNoHostDeTeste.RegistrarSePendenteAsync(fernanda);
        await PublicarPeloGestorAsync(diogo, true);
        await AceitesNoHostDeTeste.RegistrarSePendenteAsync(diogo);
        using HttpResponseMessage resposta = await RevogarAsync(diogo, isabella, "Motivo de teste.", Isabella.Email);
        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Publicar_Exigente_ConservaProtecaoDoUltimoRepresentante()
    {
        using HttpClient diogo = await PublicadorAsync();
        Guid concessao = await ConcessoesDeTeste.ConcederGovernancaAsync(Fixture.Factory.Services, Fernanda.ContaId.ToString(), TipoDeGovernanca.RepresentanteDoControlador, Fernanda.Email);
        using HttpClient fernanda = Cliente(Fernanda);
        await AceitesNoHostDeTeste.RegistrarSePendenteAsync(fernanda);
        await PublicarPeloGestorAsync(diogo, true);
        (await fernanda.GetAsync($"{Rota}?fila=protecao_de_dados")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await ConcessoesAsync(Fernanda, PerfisDeSistema.RepresentanteDoControladorId)).Single().EstaAtiva(DateTimeOffset.UtcNow).Should().BeTrue();
        await AceitesNoHostDeTeste.RegistrarSePendenteAsync(diogo);
        await ConferirRecusaDeRevogacaoAsync(diogo, concessao, "uniplus.autorizacao.concessao.ultimo_representante");
    }

    [Fact]
    public async Task Publicar_NaoExigenteDepoisDoAceiteDaSegunda_ContinuaAutorizada()
    {
        using HttpClient diogo = await PublicadorAsync();
        await ConcessoesDeTeste.ConcederGovernancaAsync(Fixture.Factory.Services, Fernanda.ContaId.ToString(), TipoDeGovernanca.GestorDeAcessos, Fernanda.Email);
        using HttpClient fernanda = Cliente(Fernanda);
        await AceitesNoHostDeTeste.RegistrarSePendenteAsync(fernanda);
        Guid segunda = await PublicarPeloGestorAsync(diogo, true);
        await AceitesNoHostDeTeste.RegistrarSePendenteAsync(fernanda);
        await AceitesNoHostDeTeste.RegistrarSePendenteAsync(diogo);
        (await PublicarAsync(diogo, "terceira", segunda, false)).StatusCode.Should().Be(HttpStatusCode.Created);
        (await fernanda.GetAsync("/api/autorizacao/concessoes")).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Pedido_FixadoNaPrimeiraEAceitoAposSegundaExigente_NascePendente()
    {
        (Guid perfil, Guid unidade) = await CenarioAsync();
        using HttpClient betina = Cliente(Betina);
        using HttpClient fernanda = Cliente(Fernanda);
        using HttpClient diogo = await PublicadorAsync();
        Guid pedido = await CriarAsync(betina, perfil, unidade, Fernanda);
        (await TermoNoHostDeTeste.FixadaAsync(Fixture.Factory.Services, pedido)).Should().Be(Vigente!.Id);
        await PublicarPeloGestorAsync(diogo, true);
        (await AceitarAsync(fernanda, pedido)).StatusCode.Should().Be(HttpStatusCode.OK);
        await AprovarPedidoAsync(diogo, pedido);
        (await ConcessoesAsync(Fernanda, perfil)).Single().EstaAtiva(DateTimeOffset.UtcNow).Should().BeTrue();
        await ConferirPendenciaDoPerfilAsync(fernanda, perfil);
    }

    private async Task AprovarPedidoAsync(HttpClient diogo, Guid pedido)
    {
        await AceitesNoHostDeTeste.RegistrarSePendenteAsync(diogo);
        (await EnviarAsync(diogo, HttpMethod.Post, $"{Rota}/{pedido}/aprovacoes")).StatusCode.Should().Be(HttpStatusCode.OK);
        using HttpClient marlene = await ClienteComPermissoesAsync(Marlene, AprovarProtecaoDeDados);
        (await EnviarAsync(marlene, HttpMethod.Post, $"{Rota}/{pedido}/aprovacoes")).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    private static async Task ConferirPendenciaDoPerfilAsync(HttpClient pessoa, Guid perfil)
    {
        JsonElement perfis = (await LerAsync(pessoa, "/api/profile/me")).GetProperty("perfis");
        perfis.EnumerateArray().Single(p => p.GetProperty("perfilId").GetGuid() == perfil)
            .GetProperty("aguardaAceiteDoTermo").GetBoolean().Should().BeTrue();
    }

    [Fact]
    public async Task Publicar_Declaracoes_AparecemNasLeituras()
    {
        using HttpClient diogo = await PublicadorAsync();
        await ConcessoesDeTeste.ConcederGovernancaAsync(Fixture.Factory.Services, Fernanda.ContaId.ToString(), TipoDeGovernanca.GestorDeAcessos, Fernanda.Email);
        using HttpClient fernanda = Cliente(Fernanda);
        await AceitesNoHostDeTeste.RegistrarSePendenteAsync(fernanda);
        await PublicarPeloGestorAsync(diogo, true);
        await AceitesNoHostDeTeste.RegistrarSePendenteAsync(diogo);
        await ConferirLeiturasAsync(diogo, fernanda, true);
        Guid segunda = (await LerAsync(diogo, $"{RotaDoTermo}/vigente")).GetProperty("id").GetGuid();
        (await PublicarAsync(diogo, "terceira", segunda, false)).StatusCode.Should().Be(HttpStatusCode.Created);
        await ConferirLeiturasAsync(diogo, fernanda, false);
    }

    private async Task<Guid> PublicarPeloGestorAsync(HttpClient diogo, bool exige)
    {
        await AceitesNoHostDeTeste.RegistrarSePendenteAsync(diogo);
        JsonElement versao = await CorpoAsync(await PublicarAsync(diogo, "segunda", Vigente!.Id, exige), HttpStatusCode.Created);
        return versao.GetProperty("id").GetGuid();
    }

    private static async Task ConferirErroDeCampoAsync(HttpResponseMessage resposta, string codigo)
    {
        JsonElement corpo = await CorpoAsync(resposta, HttpStatusCode.UnprocessableEntity);
        JsonElement erro = corpo.GetProperty("errors").EnumerateArray().Single(e => e.GetProperty("field").GetString() == Campo);
        erro.GetProperty("code").GetString().Should().Be(codigo);
    }

    private static async Task ConferirBloqueioSemDadosAsync(HttpClient pessoa)
    {
        using HttpResponseMessage resposta = await pessoa.GetAsync("/api/autorizacao/concessoes");
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        corpo.Should().Contain("uniplus.auth.aceite_do_termo_de_confidencialidade_pendente");
        corpo.Should().NotContain(Fernanda.Nome).And.NotContain(Fernanda.Email).And.NotContain(Fernanda.Username);
    }

    private static async Task ConferirRecusaDeRevogacaoAsync(HttpClient diogo, Guid concessao, string codigo)
    {
        using HttpResponseMessage resposta = await RevogarAsync(diogo, concessao, "Motivo de teste.", Fernanda.Email);
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await resposta.Content.ReadAsStringAsync()).Should().Contain(codigo);
    }

    private static async Task ConferirLeiturasAsync(HttpClient diogo, HttpClient pessoa, bool esperado)
    {
        (await LerAsync(diogo, $"{RotaDoTermo}/vigente")).GetProperty(Campo).GetBoolean().Should().Be(esperado);
        JsonElement lista = await LerAsync(diogo, $"{RotaDoTermo}/versoes");
        JsonElement itens = lista.ValueKind == JsonValueKind.Array ? lista : lista.GetProperty("items");
        itens.EnumerateArray().Single(v => v.GetProperty("vigente").GetBoolean()).GetProperty(Campo).GetBoolean().Should().Be(esperado);
        using HttpRequestMessage pedido = new(HttpMethod.Get, "/api/autorizacao/aceites-pendentes");
        pedido.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.uniplus.aceite-pendente.v1+json"));
        JsonElement pendencias = await CorpoAsync(await pessoa.SendAsync(pedido), HttpStatusCode.OK);
        pendencias.EnumerateArray().Single().GetProperty("versao").GetProperty(Campo).GetBoolean().Should().Be(esperado);
    }
}
