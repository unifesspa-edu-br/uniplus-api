namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.AcessoAosDadosDoProcesso;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.ConsultaDosConvocadosPelaRotaDeTeste;

/// <summary>As chamadas, o resumo e a lista dos convocados para a avaliação biopsicossocial no host real. Pessoas fictícias.</summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class ConvocadosDaBiopsicossocialNoHostTests(CascadingFixture fixture)
{
    [Fact(DisplayName = "O suplente vê a chamada, o resumo e quem ainda não enviou, com os tipos de deficiência e sem CID nem laudo")]
    public async Task Suplente_ConsultaAsTresRotas()
    {
        ConsultaDosConvocadosPelaRotaDeTeste consulta = await HabilitadaAsync(nameof(Suplente_ConsultaAsTresRotas));
        List<EnvioAConferir> pessoas = await consulta.Convocados.ConvocarAsync(2, SituacaoDoPreenchimento.Rascunho);
        await GravarAsync(consulta, pessoas[0], PersonasDeTeste.NomeKevinCarvalho, "FISICA", "VISUAL");
        Guid chamada = await consulta.ChamadaDeAsync(pessoas[0]);

        using HttpResponseMessage chamadas = await consulta.ObterAsync(consulta.RotaDasChamadas);
        using HttpResponseMessage resumo = await consulta.ObterAsync(consulta.RotaDoResumo(chamada));
        using HttpResponseMessage lista = await consulta.ConsultarAsync(consulta.RotaDaLista(chamada));

        (await CorpoAsync(chamadas)).GetProperty("chamadas")[0].GetProperty("id").GetGuid().Should().Be(chamada);
        (await CorpoAsync(resumo)).GetProperty("totalDePessoas").GetInt32().Should().Be(2);
        (await ConvocacoesAsync(lista)).Should().BeEquivalentTo(pessoas.Select(static pessoa => pessoa.ConvocacaoId));
        ConferirPessoa(await CorpoAsync(lista), pessoas[0]);
    }

    [Fact(DisplayName = "O perfil da análise dos convocados traz a permissão da consulta")]
    public async Task PerfilDaAnalise_Consulta()
    {
        string[] permissoes = PerfisDeOperacaoDoRepositorio.PermissoesDo("Análise dos convocados");
        ConsultaDosConvocadosPelaRotaDeTeste consulta = await CriarAsync(fixture, nameof(PerfilDaAnalise_Consulta));
        await ConcessoesDeTeste.ConcederPermissoesNaUnidadeAsync(
            fixture.Factory.Services, consulta.Conta, UnidadesDeTeste.Cga.OrigemId, permissoes);
        await consulta.DesignarAsync();

        using HttpResponseMessage chamadas = await consulta.ObterAsync(consulta.RotaDasChamadas);

        (await CorpoAsync(chamadas)).GetProperty("chamadas").GetArrayLength().Should().Be(0);
    }

    [Fact(DisplayName = "A busca por nome e o filtro de deficiência valem juntos, a página seguinte continua e o endereço não leva o texto")]
    public async Task Consultar_FiltrosEPaginas()
    {
        ConsultaDosConvocadosPelaRotaDeTeste consulta = await HabilitadaAsync(nameof(Consultar_FiltrosEPaginas));
        List<EnvioAConferir> pessoas = await QuatroConvocadosAsync(consulta);
        object filtros = new { busca = "carvalho kevin", tipoDeDeficiencia = "VISUAL" };
        string rota = consulta.RotaDaLista(await consulta.ChamadaDeAsync(pessoas[0]));

        using HttpResponseMessage pagina = await consulta.ConsultarAsync($"{rota}?limit=1&include_total=true", filtros);
        using HttpResponseMessage seguinte = await consulta.ConsultarAsync(ProximaPagina(pagina), filtros);

        pagina.Headers.GetValues("X-Total-Count").Should().Equal("2");
        ProximaPagina(pagina).Should().NotContainEquivalentOf("kevin").And.NotContainEquivalentOf("visual");
        Guid[] achadas = [.. await ConvocacoesAsync(pagina), .. await ConvocacoesAsync(seguinte)];
        achadas.Should().BeEquivalentTo([pessoas[0].ConvocacaoId, pessoas[1].ConvocacaoId]);
    }

    [Fact(DisplayName = "O tipo de deficiência que o edital não tem devolve a lista vazia")]
    public async Task Consultar_FiltroDesconhecido_Vazia()
    {
        ConsultaDosConvocadosPelaRotaDeTeste consulta = await HabilitadaAsync(nameof(Consultar_FiltroDesconhecido_Vazia));
        List<EnvioAConferir> pessoas = await QuatroConvocadosAsync(consulta);

        using HttpResponseMessage lista = await consulta.ConsultarAsync(
            consulta.RotaDaLista(await consulta.ChamadaDeAsync(pessoas[0])), new { tipoDeDeficiencia = "DESCONHECIDO" });

        (await ConvocacoesAsync(lista)).Should().BeEmpty();
    }

    [Fact(DisplayName = "A busca fora do tamanho é recusada no campo")]
    public async Task Consultar_BuscaCurta_Recusa()
    {
        ConsultaDosConvocadosPelaRotaDeTeste consulta = await HabilitadaAsync(nameof(Consultar_BuscaCurta_Recusa));
        EnvioAConferir pessoa = (await consulta.Convocados.ConvocarAsync(1)).Single();

        using HttpResponseMessage recusada = await consulta.ConsultarAsync(
            consulta.RotaDaLista(await consulta.ChamadaDeAsync(pessoa)), new { busca = "ab" });

        recusada.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        using JsonDocument corpo = JsonDocument.Parse(await recusada.Content.ReadAsStringAsync());
        JsonElement erro = corpo.RootElement.GetProperty("errors")[0];
        erro.GetProperty("field").GetString().Should().Be("busca");
        erro.GetProperty("code").GetString().Should().Be("uniplus.selecao.avaliacao.termo_da_busca_invalido");
    }

    [Fact(DisplayName = "Cada pessoa mostrada tem um registro de acesso, com a permissão da consulta")]
    public async Task Consultar_UmRegistroPorPessoa()
    {
        ConsultaDosConvocadosPelaRotaDeTeste consulta = await HabilitadaAsync(nameof(Consultar_UmRegistroPorPessoa));
        List<EnvioAConferir> pessoas = await consulta.Convocados.ConvocarAsync(3);

        using HttpResponseMessage lista = await consulta.ConsultarAsync(consulta.RotaDaLista(await consulta.ChamadaDeAsync(pessoas[0])));

        lista.StatusCode.Should().Be(HttpStatusCode.OK);
        fixture.Factory.Services.GetRequiredService<RegistroDeDecisoesDeTeste>().Registrados
            .Where(registro => registro.ProcessoId == consulta.Convocados.ProcessoId && registro.InscricaoId is not null)
            .Select(static registro => (registro.InscricaoId!.Value, registro.Permissao)).Should().BeEquivalentTo(pessoas.Select(static pessoa =>
                (pessoa.InscricaoId, PermissaoSelecao.ConvocadosDaAvaliacaoBiopsicossocialConsultar.Codigo)));
    }

    [Fact(DisplayName = "Sem o registro de acesso gravado a resposta é 503, sem nenhum dado")]
    public async Task Consultar_RegistroIndisponivel_503SemDado()
    {
        using LogsCapturados logs = new();
        await using WebApplicationFactory<HostAssemblyMarker> host = ComLogs(logs, static services => services.RecusarRegistroDeInscricao());

        using HttpResponseMessage recusada = await ProcurarAsync(nameof(Consultar_RegistroIndisponivel_503SemDado), host);

        recusada.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        recusada.Headers.CacheControl!.NoStore.Should().BeTrue();
        SemDado([await recusada.Content.ReadAsStringAsync()]);
        SemDado(logs.Mensagens);
    }

    [Fact(DisplayName = "Nem o nome, nem o termo da busca, nem a deficiência vão ao log")]
    public async Task Consultar_NadaDaPessoaNoLog()
    {
        using LogsCapturados logs = new();
        await using WebApplicationFactory<HostAssemblyMarker> host = ComLogs(logs, static _ => { });

        using HttpResponseMessage lista = await ProcurarAsync(nameof(Consultar_NadaDaPessoaNoLog), host);

        (await ConvocacoesAsync(lista)).Should().ContainSingle();
        SemDado(logs.Mensagens);
    }

    private async Task<HttpResponseMessage> ProcurarAsync(string nome, WebApplicationFactory<HostAssemblyMarker> host)
    {
        ConsultaDosConvocadosPelaRotaDeTeste consulta = await HabilitadaAsync(nome);
        EnvioAConferir pessoa = (await consulta.Convocados.ConvocarAsync(1)).Single();
        await GravarAsync(consulta, pessoa, PersonasDeTeste.NomeKevinCarvalho, "VISUAL");
        return await consulta.ConsultarAsync(consulta.RotaDaLista(await consulta.ChamadaDeAsync(pessoa)),
            new { busca = "carvalho", tipoDeDeficiencia = "VISUAL" }, host);
    }

    // As duas primeiras têm o nome e a deficiência procurados; a terceira, só o nome; a quarta, só a deficiência.
    private async Task<List<EnvioAConferir>> QuatroConvocadosAsync(ConsultaDosConvocadosPelaRotaDeTeste consulta)
    {
        List<EnvioAConferir> pessoas = await consulta.Convocados.ConvocarAsync(4);
        await GravarAsync(consulta, pessoas[0], PersonasDeTeste.NomeKevinCarvalho, "VISUAL");
        await GravarAsync(consulta, pessoas[1], PersonasDeTeste.NomeKevinCarvalho, "VISUAL");
        await GravarAsync(consulta, pessoas[2], PersonasDeTeste.NomeKevinCarvalho);
        await GravarAsync(consulta, pessoas[3], PersonasDeTeste.NomeFernandaDrumond, "VISUAL");
        return pessoas;
    }

    private Task GravarAsync(ConsultaDosConvocadosPelaRotaDeTeste consulta, EnvioAConferir pessoa, string nome, params string[] tipos) =>
        RespostasDaInscricaoGravadasDeTeste.GravarAsync(fixture, consulta.Convocados, pessoa, nome, tipos);

    private async Task<ConsultaDosConvocadosPelaRotaDeTeste> HabilitadaAsync(string nome)
    {
        ConsultaDosConvocadosPelaRotaDeTeste consulta = await CriarAsync(fixture, nome);
        await consulta.HabilitarAsync();
        return consulta;
    }

    private WebApplicationFactory<HostAssemblyMarker> ComLogs(LogsCapturados logs, Action<IServiceCollection> trocar) =>
        fixture.Factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.TrocarServicoDeTeste(ServiceDescriptor.Singleton<ILoggerFactory>(new FabricaCapturadora(logs)));
            trocar(services);
        }));

    private static void SemDado(IReadOnlyCollection<string> textos) => textos.Should().NotBeEmpty().And.OnlyContain(static texto =>
        !texto.Contains("carvalho", StringComparison.OrdinalIgnoreCase) && !texto.Contains("VISUAL", StringComparison.Ordinal));

    private static void ConferirPessoa(JsonElement lista, EnvioAConferir pessoa)
    {
        JsonElement linha = lista.EnumerateArray().Single(item => item.GetProperty("convocacaoId").GetGuid() == pessoa.ConvocacaoId);
        linha.EnumerateObject().Select(static campo => campo.Name).Should()
            .BeEquivalentTo("convocacaoId", "numeroInscricao", "nome", "modalidade", "deficiencias");
        linha.GetProperty("nome").GetString().Should().Be(PersonasDeTeste.NomeKevinCarvalho);
        linha.GetProperty("modalidade").GetProperty("codigo").GetString().Should().Be("AC");
        linha.GetProperty("deficiencias").EnumerateArray().Select(static tipo => tipo.GetProperty("codigo").GetString()).Should().Equal("FISICA", "VISUAL");
        lista.GetRawText().Should().NotContainEquivalentOf("\"cid\"").And.NotContainEquivalentOf("laudo");
    }

    private static string ProximaPagina(HttpResponseMessage resposta)
    {
        string proxima = string.Join(",", resposta.Headers.GetValues("Link")).Split(',').Select(static parte => parte.Trim())
            .Single(static parte => parte.EndsWith("rel=\"next\"", StringComparison.Ordinal));
        int inicio = proxima.IndexOf('<', StringComparison.Ordinal) + 1;
        return new Uri(proxima[inicio..proxima.IndexOf('>', StringComparison.Ordinal)], UriKind.Absolute).PathAndQuery;
    }
}
