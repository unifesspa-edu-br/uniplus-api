namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using Chamada = Unifesspa.UniPlus.Ingresso.Domain.Entities.Chamada;

/// <summary>A lista de julgamentos de recurso da banca, pela API inteira, com permissão, designação e impedimento do banco.</summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class JulgamentosDaBancaEndpointTests(CascadingFixture fixture)
{
    private static string NovaConta() => $"julgamentos.{Guid.NewGuid():N}";

    private static DateTimeOffset NoFuturo => DateTimeOffset.UtcNow.AddDays(1);

    private static DateTimeOffset NoPassado => DateTimeOffset.UtcNow.AddHours(-1);

    [Fact(DisplayName = "O item traz quem recorreu, a análise, a decisão, o prazo e a situação, registra a inscrição e não se guarda")]
    public async Task Item_IdentificaERegistra()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioAsync();
        VinculosDaBanca banca = await cenario.BancaDeRecursoAsync();
        string conta = await DesignadaAsync(cenario, banca);
        DateTimeOffset fim = NoFuturo;
        JulgamentoDeRecurso julgamento = await GravarAsync(cenario, PersonasDeTeste.FernandaDrumond, fim, banca.BancaId);

        using HttpResponseMessage resposta = await ConsultarAsync(Rota(cenario, banca), conta);

        (resposta.Headers.CacheControl?.NoStore).Should().BeTrue();
        JsonElement item = (await ItensAsync(resposta)).Should().ContainSingle().Subject;
        ExigirOItem(item, julgamento.Id, fim);
        await ExigirQuemRecorreuAsync(cenario, item, julgamento.InscricaoId);
        RegistrosPorInscricao(conta).Should().ContainSingle().Which.InscricaoId.Should().Be(julgamento.InscricaoId);
    }

    [Fact(DisplayName = "A consulta do julgamento traz o número, o nome e a análise contestada, e registra a inscrição")]
    public async Task Consulta_IdentificaERegistra()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioAsync();
        VinculosDaBanca banca = await cenario.BancaDeRecursoAsync();
        string conta = await DesignadaAsync(cenario, banca);
        JulgamentoDeRecurso julgamento = await GravarAsync(cenario, PersonasDeTeste.FernandaDrumond, NoFuturo, banca.BancaId);

        using HttpResponseMessage resposta = await ConsultarAsync($"{Rota(cenario, banca)}/{julgamento.Id}", conta);

        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, corpo);
        using JsonDocument consulta = JsonDocument.Parse(corpo);
        await ExigirQuemRecorreuAsync(cenario, consulta.RootElement, julgamento.InscricaoId);
        RegistrosPorInscricao(conta).Should().ContainSingle().Which.InscricaoId.Should().Be(julgamento.InscricaoId);
    }

    [Fact(DisplayName = "No recurso de uma chamada, o item diz a chamada e o número dela, e a inscrição sem nome vem sem o campo")]
    public async Task DeUmaChamada_SemNome()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioAsync();
        VinculosDaBanca banca = await cenario.BancaDeRecursoAsync();
        string conta = await DesignadaAsync(cenario, banca);
        Chamada chamada = ProcessoComHabilitacaoDeTeste.NovaChamada(cenario.ProcessoId, cenario.VersaoId, "fase", 1);
        cenario.Contexto.Set<Chamada>().Add(chamada);
        await cenario.Contexto.SaveChangesAsync();
        await JulgamentoComRecursoNoBanco.GravarContraAsync(fixture.Factory.Services, cenario, PersonasDeTeste.KevinCarvalho, NoFuturo,
            await JulgamentoComRecursoNoBanco.DecisaoDaFaseAsync(cenario, chamadaId: chamada.Id), banca.BancaId);

        using HttpResponseMessage resposta = await ConsultarAsync(Rota(cenario, banca), conta);

        JsonElement item = (await ItensAsync(resposta)).Should().ContainSingle().Subject;
        item.TryGetProperty("nome", out _).Should().BeFalse();
        JsonElement daChamada = item.GetProperty("analiseContestada").GetProperty("chamada");
        (daChamada.GetProperty("id").GetGuid(), daChamada.GetProperty("numero").GetInt32()).Should().Be((chamada.Id, 1));
    }

    [Theory(DisplayName = "Sem conseguir registrar o acesso à inscrição, a lista e a consulta respondem 503 sem dado de quem recorreu")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RegistroFalha_Indisponivel(bool deUmJulgamento)
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioAsync();
        VinculosDaBanca banca = await cenario.BancaDeRecursoAsync();
        string conta = await DesignadaAsync(cenario, banca);
        JulgamentoDeRecurso julgamento = await GravarAsync(cenario, PersonasDeTeste.FernandaDrumond, NoFuturo, banca.BancaId);
        await using WebApplicationFactory<HostAssemblyMarker> comFalha = fixture.Factory.WithWebHostBuilder(static construtor =>
            construtor.ConfigureServices(static servicos => servicos.TrocarServicoDeTeste(
                ServiceDescriptor.Singleton<IRegistroOperacionalRestrito, RegistroQueFalhaNaInscricao>())));
        using HttpClient client = comFalha.CreateClient();

        using HttpResponseMessage resposta = await ConsultarComAsync(
            client, deUmJulgamento ? $"{Rota(cenario, banca)}/{julgamento.Id}" : Rota(cenario, banca), conta);

        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable, corpo);
        corpo.Should().NotContain(PersonasDeTeste.NomeSocialFernandaDrumond).And.NotContain(julgamento.InscricaoId.ToString());
    }

    [Fact(DisplayName = "A situação é aguardando antes do fim do prazo, pronto depois dele e decidido com a decisão, que continua na lista")]
    public async Task Situacoes()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioAsync();
        VinculosDaBanca banca = await cenario.BancaDeRecursoAsync();
        string conta = await DesignadaAsync(cenario, banca);
        await GravarAsync(cenario, PersonasDeTeste.FernandaDrumond, NoFuturo, banca.BancaId);
        await GravarAsync(cenario, PersonasDeTeste.KevinCarvalho, NoPassado, banca.BancaId);
        JulgamentoDeRecurso decidido = await GravarAsync(cenario, PersonasDeTeste.ErickIsaacRamos, NoPassado, banca.BancaId);
        await RecursoEncaminhadoNoBanco.DecidirAsync(cenario.Contexto, decidido);

        using HttpResponseMessage resposta = await ConsultarAsync(Rota(cenario, banca), conta);

        (await ItensAsync(resposta)).Select(static item => item.GetProperty("situacao").GetProperty("codigo").GetString())
            .Should().Equal("AGUARDANDO_FIM_DO_PRAZO", "PRONTO_PARA_JULGAR", "DECIDIDO");
    }

    [Theory(DisplayName = "O filtro por situação traz só os julgamentos dela, com o total quando pedido")]
    [InlineData("AGUARDANDO_FIM_DO_PRAZO", 0)]
    [InlineData("PRONTO_PARA_JULGAR", 1)]
    [InlineData("DECIDIDO", 2)]
    public async Task FiltroPorSituacao(string situacao, int posicao)
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioAsync();
        VinculosDaBanca banca = await cenario.BancaDeRecursoAsync();
        string conta = await DesignadaAsync(cenario, banca);
        JulgamentoDeRecurso[] julgamentos = await UmEmCadaSituacaoAsync(cenario, banca.BancaId);

        using HttpResponseMessage resposta = await ConsultarAsync($"{Rota(cenario, banca)}?situacao={situacao}&include_total=true", conta);

        (await ItensAsync(resposta)).Should().ContainSingle().Which.GetProperty("id").GetGuid().Should().Be(julgamentos[posicao].Id);
        resposta.Headers.GetValues("X-Total-Count").Should().Equal("1");
    }

    [Fact(DisplayName = "A lista filtrada continua pelo cursor, e sem pedir o total o cabeçalho não vem")]
    public async Task FiltroPorSituacao_Paginado()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioAsync();
        VinculosDaBanca banca = await cenario.BancaDeRecursoAsync();
        string conta = await DesignadaAsync(cenario, banca);
        JulgamentoDeRecurso primeiro = await GravarAsync(cenario, PersonasDeTeste.FernandaDrumond, NoPassado, banca.BancaId);
        await GravarAsync(cenario, PersonasDeTeste.KevinCarvalho, NoFuturo, banca.BancaId);
        JulgamentoDeRecurso segundo = await GravarAsync(cenario, PersonasDeTeste.ErickIsaacRamos, NoPassado, banca.BancaId);

        using HttpResponseMessage inicio = await ConsultarAsync(Rota(cenario, banca) + "?situacao=PRONTO_PARA_JULGAR&limit=1", conta);
        using HttpResponseMessage fim = await ConsultarAsync(ProximaPagina(inicio), conta);

        (await ItensAsync(inicio)).Should().ContainSingle().Which.GetProperty("id").GetGuid().Should().Be(primeiro.Id);
        (await ItensAsync(fim)).Should().ContainSingle().Which.GetProperty("id").GetGuid().Should().Be(segundo.Id);
        inicio.Headers.Contains("X-Total-Count").Should().BeFalse();
    }

    [Fact(DisplayName = "A situação que não existe é recusada")]
    public async Task FiltroPorSituacao_Desconhecida()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioAsync();
        VinculosDaBanca banca = await cenario.BancaDeRecursoAsync();
        string conta = await DesignadaAsync(cenario, banca);

        await ExigirRecusaAsync(Rota(cenario, banca) + "?situacao=ENCERRADO", conta, HttpStatusCode.BadRequest);
    }

    [Fact(DisplayName = "O recurso encaminhado de novo sai da lista da banca anterior e aparece na da nova")]
    public async Task Reencaminhado_SaiDaBancaAnterior()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioAsync();
        VinculosDaBanca anterior = await cenario.BancaDeRecursoAsync();
        VinculosDaBanca nova = await cenario.BancaDaEtapaAsync();
        string conta = await DesignadaAsync(cenario, anterior);
        await cenario.DesignarAsync(nova, Pessoa(conta), FuncaoNaBanca.Integrante);
        JulgamentoDeRecurso julgamento = await GravarAsync(cenario, PersonasDeTeste.FernandaDrumond, NoFuturo, anterior.BancaId, nova.BancaId);

        using HttpResponseMessage daAnterior = await ConsultarAsync(Rota(cenario, anterior), conta);
        using HttpResponseMessage daNova = await ConsultarAsync(Rota(cenario, nova), conta);

        (await ItensAsync(daAnterior)).Should().BeEmpty();
        (await ItensAsync(daNova)).Should().ContainSingle().Which.GetProperty("id").GetGuid().Should().Be(julgamento.Id);
    }

    [Fact(DisplayName = "A banca que a configuração não indica para recurso só responde enquanto tem recurso pendente")]
    public async Task BancaForaDaConfiguracao_ComPendente()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioAsync();
        string conta = await DesignadaAsync(cenario, cenario.Banca);
        using (HttpResponseMessage antes = await ConsultarAsync(Rota(cenario, cenario.Banca), conta))
        {
            antes.StatusCode.Should().Be(HttpStatusCode.NotFound);
        }

        await GravarAsync(cenario, PersonasDeTeste.FernandaDrumond, NoFuturo, cenario.Banca.BancaId);
        using HttpResponseMessage depois = await ConsultarAsync(Rota(cenario, cenario.Banca), conta);

        (await ItensAsync(depois)).Should().ContainSingle();
    }

    [Fact(DisplayName = "Quem não está designado à banca, ou o está só em outra, recebe não encontrado")]
    public async Task SemDesignacaoNaBanca_NaoEncontrado()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioAsync();
        VinculosDaBanca banca = await cenario.BancaDeRecursoAsync();
        string semDesignacao = await ContaNaUnidadeAsync(UnidadesDeTeste.Ceps.OrigemId);
        string emOutraBanca = await DesignadaAsync(cenario, await cenario.BancaDaEtapaAsync());

        await ExigirRecusaAsync(Rota(cenario, banca), semDesignacao, HttpStatusCode.NotFound);
        await ExigirRecusaAsync(Rota(cenario, banca), emOutraBanca, HttpStatusCode.NotFound);
    }

    [Fact(DisplayName = "O suplente sem substituição registrada recebe não encontrado")]
    public async Task Suplente_NaoEncontrado()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioAsync();
        VinculosDaBanca banca = await cenario.BancaDeRecursoAsync();
        string conta = await ContaNaUnidadeAsync(UnidadesDeTeste.Ceps.OrigemId);
        await cenario.DesignarAsync(banca, Pessoa(conta), FuncaoNaBanca.Integrante, TitularidadeNaBanca.Suplente);

        await ExigirRecusaAsync(Rota(cenario, banca), conta, HttpStatusCode.NotFound);
    }

    [Fact(DisplayName = "A permissão concedida em outra unidade não alcança a banca")]
    public async Task PermissaoEmOutraUnidade_NaoEncontrado()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioAsync();
        VinculosDaBanca banca = await cenario.BancaDeRecursoAsync();
        string conta = await ContaNaUnidadeAsync(UnidadesDeTeste.Cga.OrigemId);
        await cenario.DesignarAsync(banca, Pessoa(conta), FuncaoNaBanca.Presidencia);

        await ExigirRecusaAsync(Rota(cenario, banca), conta, HttpStatusCode.NotFound);
    }

    [Fact(DisplayName = "Quem está inscrito no processo é impedido, mesmo designado")]
    public async Task Inscrita_Impedida()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioAsync();
        VinculosDaBanca banca = await cenario.BancaDeRecursoAsync();
        string conta = await DesignadaAsync(cenario, banca);
        await cenario.InscreverAsync(Pessoa(conta));

        await ExigirRecusaAsync(Rota(cenario, banca), conta, HttpStatusCode.Forbidden);
    }

    [Fact(DisplayName = "Sem autenticação a resposta é 401")]
    public async Task SemAutenticacao_NaoAutenticado()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioAsync();

        await ExigirRecusaAsync(Rota(cenario, await cenario.BancaDeRecursoAsync()), conta: null, HttpStatusCode.Unauthorized);
    }

    [Fact(DisplayName = "A banca sem recurso responde lista vazia, e o limite acima do máximo é recusado")]
    public async Task ListaVaziaELimiteInvalido()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioAsync();
        VinculosDaBanca banca = await cenario.BancaDeRecursoAsync();
        string conta = await DesignadaAsync(cenario, banca);

        using HttpResponseMessage vazia = await ConsultarAsync(Rota(cenario, banca), conta);

        (await ItensAsync(vazia)).Should().BeEmpty();
        await ExigirRecusaAsync(Rota(cenario, banca) + "?limit=101", conta, HttpStatusCode.UnprocessableEntity);
    }

    [Fact(DisplayName = "A lista continua pelo cursor do cabeçalho Link")]
    public async Task Paginacao_PeloCursor()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioAsync();
        VinculosDaBanca banca = await cenario.BancaDeRecursoAsync();
        string conta = await DesignadaAsync(cenario, banca);
        JulgamentoDeRecurso primeiro = await GravarAsync(cenario, PersonasDeTeste.FernandaDrumond, NoFuturo, banca.BancaId);
        JulgamentoDeRecurso segundo = await GravarAsync(cenario, PersonasDeTeste.KevinCarvalho, NoFuturo, banca.BancaId);

        using HttpResponseMessage inicio = await ConsultarAsync(Rota(cenario, banca) + "?limit=1", conta);
        using HttpResponseMessage fim = await ConsultarAsync(ProximaPagina(inicio), conta);

        (await ItensAsync(inicio)).Should().ContainSingle().Which.GetProperty("id").GetGuid().Should().Be(primeiro.Id);
        (await ItensAsync(fim)).Should().ContainSingle().Which.GetProperty("id").GetGuid().Should().Be(segundo.Id);
    }

    private static PessoaDaBanca Pessoa(string conta) => new(TestAuthHandler.DefaultIssuer, conta);

    // Na ordem: o que aguarda o fim do prazo, o pronto para julgar e o decidido.
    private async Task<JulgamentoDeRecurso[]> UmEmCadaSituacaoAsync(CenarioDeDesignacaoParaAutorizacao cenario, Guid banca)
    {
        JulgamentoDeRecurso aguardando = await GravarAsync(cenario, PersonasDeTeste.FernandaDrumond, NoFuturo, banca);
        JulgamentoDeRecurso pronto = await GravarAsync(cenario, PersonasDeTeste.KevinCarvalho, NoPassado, banca);
        JulgamentoDeRecurso decidido = await GravarAsync(cenario, PersonasDeTeste.ErickIsaacRamos, NoPassado, banca);
        await RecursoEncaminhadoNoBanco.DecidirAsync(cenario.Contexto, decidido);
        return [aguardando, pronto, decidido];
    }

    private static string Rota(CenarioDeDesignacaoParaAutorizacao cenario, VinculosDaBanca banca) =>
        $"/api/selecao/processos-seletivos/{cenario.ProcessoId}/fases/{banca.FaseId}/bancas/{banca.BancaId}/julgamentos-de-recurso";

    private static void ExigirOItem(JsonElement item, Guid julgamentoId, DateTimeOffset fimDoPrazo)
    {
        item.EnumerateObject().Select(static campo => campo.Name).Should().BeEquivalentTo(
            "id", "numeroInscricao", "nome", "analiseContestada", "decisao", "encaminhadoEm", "fimDoPrazoDeRecurso", "situacao",
            "decididoPorUmaPessoa", "atribuicao");
        (item.GetProperty("decididoPorUmaPessoa").GetBoolean(), item.GetProperty("atribuicao").ValueKind)
            .Should().Be((false, JsonValueKind.Null));
        item.GetProperty("id").GetGuid().Should().Be(julgamentoId);
        item.GetProperty("decisao").GetProperty("tipoDeDecisao").GetString().Should().Be("CLASSIFICACAO");
        item.GetProperty("fimDoPrazoDeRecurso").GetDateTimeOffset().Should().BeCloseTo(fimDoPrazo, TimeSpan.FromMilliseconds(1));
    }

    private static async Task ExigirQuemRecorreuAsync(
        CenarioDeDesignacaoParaAutorizacao cenario, JsonElement julgamento, Guid inscricaoId)
    {
        string numero = await cenario.Contexto.ComprovantesInscricao.AsNoTracking()
            .Where(emitido => emitido.InscricaoId == inscricaoId).Select(static emitido => emitido.NumeroInscricao).SingleAsync();
        (julgamento.GetProperty("numeroInscricao").GetString(), julgamento.GetProperty("nome").GetString())
            .Should().Be((numero, PersonasDeTeste.NomeSocialFernandaDrumond));
        JsonElement analise = julgamento.GetProperty("analiseContestada");
        analise.EnumerateObject().Select(static campo => campo.Name).Should().Equal("nome");
        analise.GetProperty("nome").GetString().Should().NotBeNullOrWhiteSpace();
    }

    private static string ProximaPagina(HttpResponseMessage resposta)
    {
        string proxima = string.Join(",", resposta.Headers.GetValues("Link")).Split(',')
            .Single(static parte => parte.EndsWith("rel=\"next\"", StringComparison.Ordinal));
        int inicio = proxima.IndexOf('<', StringComparison.Ordinal) + 1;
        return new Uri(proxima[inicio..proxima.IndexOf('>', StringComparison.Ordinal)], UriKind.Absolute).PathAndQuery;
    }

    private static async Task<IReadOnlyList<JsonElement>> ItensAsync(HttpResponseMessage resposta)
    {
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, corpo);
        using JsonDocument documento = JsonDocument.Parse(corpo);
        return [.. documento.RootElement.EnumerateArray().Select(static item => item.Clone())];
    }

    private Task<CenarioDeDesignacaoParaAutorizacao> CenarioAsync() =>
        CenarioDeDesignacaoParaAutorizacao.CriarAsync(
            () => CenarioDeDesignacaoParaAutorizacao.CriarContexto(fixture.ConnectionString), 3650);

    private async Task<string> ContaNaUnidadeAsync(Guid unidadeId)
    {
        string conta = NovaConta();
        Guid perfil = await ConcessoesDeTeste.CriarPerfilAsync(fixture.Factory.Services, PermissaoSelecao.RecursosJulgar.Codigo);
        await ConcessoesDeTeste.ConcederAsync(fixture.Factory.Services, conta, perfil, EscopoDaConcessao.DaUnidade(unidadeId));
        return conta;
    }

    private async Task<string> DesignadaAsync(CenarioDeDesignacaoParaAutorizacao cenario, VinculosDaBanca banca)
    {
        string conta = await ContaNaUnidadeAsync(UnidadesDeTeste.Ceps.OrigemId);
        await cenario.DesignarAsync(banca, Pessoa(conta), FuncaoNaBanca.Integrante);
        return conta;
    }

    private Task<JulgamentoDeRecurso> GravarAsync(
        CenarioDeDesignacaoParaAutorizacao cenario, Cpf pessoa, DateTimeOffset fim, params Guid[] bancas) =>
        JulgamentoComRecursoNoBanco.GravarAsync(fixture.Factory.Services, cenario, pessoa, fim, bancas);

    private async Task<HttpResponseMessage> ConsultarAsync(string rota, string? conta)
    {
        using HttpClient client = fixture.Factory.CreateClient();
        return await ConsultarComAsync(client, rota, conta);
    }

    private static async Task<HttpResponseMessage> ConsultarComAsync(HttpClient client, string rota, string? conta)
    {
        using HttpRequestMessage pedido = new(HttpMethod.Get, new Uri(rota, UriKind.Relative));
        if (conta is not null)
        {
            pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
            pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, conta);
        }

        return await client.SendAsync(pedido);
    }

    private async Task ExigirRecusaAsync(string rota, string? conta, HttpStatusCode esperado)
    {
        using HttpResponseMessage resposta = await ConsultarAsync(rota, conta);
        resposta.StatusCode.Should().Be(esperado, await resposta.Content.ReadAsStringAsync());
    }

    private IEnumerable<RegistroDecisaoAcesso> RegistrosPorInscricao(string conta) =>
        fixture.Factory.Services.GetRequiredService<RegistroDeDecisoesDeTeste>().Registrados
            .Where(registro => registro.AtorContaId == conta && registro.InscricaoId is not null);
}
