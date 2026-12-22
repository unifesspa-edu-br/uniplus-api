namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Chamadas;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Contracts;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static CenarioDaPublicacaoDeChamada;

/// <summary>A consulta da unidade às chamadas publicadas e aos convocados, pela rota do Ingresso.</summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class ConsultaDeChamadaEndpointTests(CascadingFixture fixture)
{
    private const string FaseNaoEncontrada = "uniplus.selecao.processo_seletivo.nao_encontrado";
    private const string ChamadaNaoEncontrada = "uniplus.ingresso.chamada.nao_encontrada";
    private const string ContaDaConsulta = "conta-que-consulta-chamadas";

    private static readonly DateTimeOffset NovoFim = Agora.AddDays(28);
    private static readonly string[] CamposDoConvocado =
        ["id", "numeroInscricao", "curso", "modalidadeCodigo", "modalidadeNome", "posicao", "situacao"];

    [Fact(DisplayName = "A lista e o detalhe trazem o total e o fim do envio adiado, sem dizer quem adiou")]
    public async Task Get_ChamadaAdiada_TrazOFimNovoEOAdiamento()
    {
        await using CenarioDaPublicacaoDeChamada cenario = await CriarComConsultaAsync("consulta com adiamento");
        Guid chamada = await PublicarAsync(cenario, 1);
        await AdiarAsync(cenario, chamada);

        using HttpResponseMessage lista = await cenario.ConsultarAsync();
        using HttpResponseMessage detalhe = await cenario.ConsultarAsync($"/{chamada}");

        await ConferirResumoAdiadoAsync(lista);
        await ConferirAdiamentoSemAutorAsync(detalhe);
        lista.Headers.CacheControl!.NoStore.Should().BeTrue();
        detalhe.Headers.CacheControl!.NoStore.Should().BeTrue();
    }

    [Fact(DisplayName = "Os convocados saem por posição, página a página, com o número e sem nome nem documento")]
    public async Task Get_Convocacoes_PaginaPorCursorSemDadoDaPessoa()
    {
        await using CenarioDaPublicacaoDeChamada cenario = await CriarComConsultaAsync("consulta dos convocados");
        Guid chamada = await PublicarAsync(cenario, 1);

        using HttpResponseMessage primeira = await cenario.ConsultarAsync($"/{chamada}/convocacoes?limit=1");
        using HttpResponseMessage segunda = await cenario.SeguirAsync(Proxima(primeira));

        JsonElement deCima = await ConvocadoUnicoAsync(primeira);
        deCima.GetProperty("numeroInscricao").GetString().Should().Be(SegundoNumero);
        deCima.EnumerateObject().Select(campo => campo.Name).Should().BeEquivalentTo(CamposDoConvocado);
        (await ConvocadoUnicoAsync(segunda)).GetProperty("numeroInscricao").GetString().Should().Be(PrimeiroNumero);
        primeira.Headers.CacheControl!.NoStore.Should().BeTrue();
        string corpo = await primeira.Content.ReadAsStringAsync();
        corpo.Should().NotContain(PersonasDeTeste.KevinCarvalho.Valor).And.NotContain("Kevin");
    }

    [Fact(DisplayName = "Cada inscrição exibida, e só ela, gera um registro de acesso")]
    public async Task Get_Convocacoes_RegistraCadaInscricaoExibida()
    {
        await using CenarioDaPublicacaoDeChamada cenario = await CriarComConsultaAsync("registro dos convocados");
        Guid chamada = await PublicarAsync(cenario, 1);

        using HttpResponseMessage uma = await cenario.ConsultarAsync($"/{chamada}/convocacoes?limit=1", ContaDaConsulta);
        int depoisDeUma = Registros(cenario).Count;
        using HttpResponseMessage duas = await cenario.ConsultarAsync($"/{chamada}/convocacoes", ContaDaConsulta);

        uma.StatusCode.Should().Be(HttpStatusCode.OK, await uma.Content.ReadAsStringAsync());
        duas.StatusCode.Should().Be(HttpStatusCode.OK, await duas.Content.ReadAsStringAsync());
        depoisDeUma.Should().Be(1);
        IReadOnlyList<RegistroDecisaoAcesso> registros = Registros(cenario);
        registros.Should().HaveCount(3).And.OnlyContain(r => r.Permissao == "ingresso:convocacoes:consultar");
        registros.Select(r => r.InscricaoId).Distinct().Should().HaveCount(2);
    }

    [Fact(DisplayName = "O registro de acesso que não se grava devolve 503, sem convocado algum")]
    public async Task Get_RegistroIndisponivel_503SemDado()
    {
        await using CenarioDaPublicacaoDeChamada cenario = await CriarComConsultaAsync("registro indisponível");
        Guid chamada = await PublicarAsync(cenario, 1);

        using HttpResponseMessage resposta = await cenario.ConsultarSemRegistroDasInscricoesAsync($"/{chamada}/convocacoes");

        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable, corpo);
        corpo.Should().NotContain(PrimeiroNumero).And.NotContain(SegundoNumero);
        resposta.Headers.CacheControl!.NoStore.Should().BeTrue();
    }

    [Theory(DisplayName = "Sem permissão, por outra unidade ou em fase inexistente, a resposta é o mesmo 404")]
    [InlineData("")]
    [InlineData("/{chamada}")]
    [InlineData("/{chamada}/convocacoes")]
    public async Task Get_SemAlcance_Mesmo404(string rota)
    {
        ArgumentNullException.ThrowIfNull(rota);
        await using CenarioDaPublicacaoDeChamada cenario = await CriarComConsultaAsync("consulta sem alcance");
        string caminho = rota.Replace("{chamada}", (await PublicarAsync(cenario, 1)).ToString(), StringComparison.Ordinal);
        await ConcederAsync(cenario, "conta-de-outra-unidade", Guid.CreateVersion7(), "ingresso:chamadas:consultar", "ingresso:convocacoes:consultar");

        using HttpResponseMessage semPermissao = await cenario.ConsultarAsync(caminho, "conta-sem-permissao");
        using HttpResponseMessage outraUnidade = await cenario.ConsultarAsync(caminho, "conta-de-outra-unidade");
        using HttpResponseMessage semFase = await cenario.ConsultarAsync(caminho, faseId: Guid.CreateVersion7());

        foreach (HttpResponseMessage resposta in new[] { semPermissao, outraUnidade, semFase })
        {
            await ConferirRecusaAsync(resposta, HttpStatusCode.NotFound, FaseNaoEncontrada);
        }
    }

    [Theory(DisplayName = "A chamada de outra fase não existe para a fase consultada")]
    [InlineData("")]
    [InlineData("/convocacoes")]
    public async Task Get_ChamadaDeOutraFase_404(string sufixo)
    {
        await using CenarioDaPublicacaoDeChamada cenario = await CriarComConsultaAsync("consulta de outra fase");
        Guid chamada = await PublicarAsync(cenario, 1);

        using HttpResponseMessage resposta = await cenario.ConsultarAsync($"/{chamada}{sufixo}", faseId: cenario.OutraFaseId);

        await ConferirRecusaAsync(resposta, HttpStatusCode.NotFound, ChamadaNaoEncontrada);
    }

    [Fact(DisplayName = "Quem tem inscrição no processo recebe 403, ainda que tenha a permissão")]
    public async Task Get_PessoaInscrita_403()
    {
        await using CenarioDaPublicacaoDeChamada cenario = await CriarComConsultaAsync("consulta por inscrito");
        Guid chamada = await PublicarAsync(cenario, 1);
        await ConcederAsync(cenario, "conta-fernanda-drumond", cenario.UnidadeDaFaseId, "ingresso:convocacoes:consultar");

        using HttpResponseMessage resposta = await cenario.ConsultarAsync($"/{chamada}/convocacoes", "conta-fernanda-drumond");

        await ConferirRecusaAsync(resposta, HttpStatusCode.Forbidden, "uniplus.auth.impedido_por_inscricao_no_processo");
    }

    [Fact(DisplayName = "A permissão de consultar chamadas não abre os convocados")]
    public async Task Get_SoConsultaDeChamadas_ConvocadosRecusados()
    {
        await using CenarioDaPublicacaoDeChamada cenario = await CriarComConsultaAsync("só as chamadas");
        Guid chamada = await PublicarAsync(cenario, 1);
        await ConcederAsync(cenario, "conta-so-das-chamadas", cenario.UnidadeDaFaseId, "ingresso:chamadas:consultar");

        using HttpResponseMessage lista = await cenario.ConsultarAsync(conta: "conta-so-das-chamadas");
        using HttpResponseMessage convocados = await cenario.ConsultarAsync($"/{chamada}/convocacoes", "conta-so-das-chamadas");

        lista.StatusCode.Should().Be(HttpStatusCode.OK, await lista.Content.ReadAsStringAsync());
        await ConferirRecusaAsync(convocados, HttpStatusCode.NotFound, FaseNaoEncontrada);
    }

    [Fact(DisplayName = "O cursor dos convocados de uma chamada é recusado em outra")]
    public async Task Get_CursorDeOutraChamada_400()
    {
        await using CenarioDaPublicacaoDeChamada cenario = await CriarComConsultaAsync("cursor de outra chamada");
        Guid primeira = await PublicarAsync(cenario, 1);
        Guid segunda = await PublicarAsync(cenario, 2);
        using HttpResponseMessage pagina = await cenario.ConsultarAsync($"/{primeira}/convocacoes?limit=1");

        using HttpResponseMessage resposta = await cenario.SeguirAsync(
            Proxima(pagina).Replace(primeira.ToString(), segunda.ToString(), StringComparison.Ordinal));

        await ConferirRecusaAsync(resposta, HttpStatusCode.BadRequest, "uniplus.cursor.invalido");
    }

    [Fact(DisplayName = "A inscrição cancelada depois de receber número continua com o número")]
    public async Task Numeros_InscricaoCancelada_ContinuaComONumero()
    {
        await using CenarioDaPublicacaoDeChamada cenario = await CriarAsync(fixture, "número de cancelada");
        Guid cancelada = await cenario.SemearCanceladaAsync("000903");
        await using AsyncServiceScope escopo = cenario.Servicos.CreateAsyncScope();

        IReadOnlyDictionary<Guid, string> numeros = await escopo.ServiceProvider.GetRequiredService<INumerosDasInscricoes>()
            .LerAsync(cenario.Publicado.ProcessoId, [cancelada], CancellationToken.None);

        numeros.Should().ContainSingle().Which.Value.Should().Be("000903");
    }

    private async Task<CenarioDaPublicacaoDeChamada> CriarComConsultaAsync(string nome)
    {
        CenarioDaPublicacaoDeChamada cenario = await CriarAsync(fixture, nome);
        foreach (string conta in new[] { ContaComPermissao, ContaDaConsulta })
        {
            await ConcederAsync(
                cenario, conta, cenario.UnidadeDaFaseId, "ingresso:chamadas:consultar", "ingresso:convocacoes:consultar");
        }

        return cenario;
    }

    private static Task<Guid> ConcederAsync(
        CenarioDaPublicacaoDeChamada cenario, string conta, Guid unidadeId, params string[] permissoes) =>
        ConcessoesDeTeste.ConcederPermissoesNaUnidadeAsync(cenario.Servicos, conta, unidadeId, permissoes);

    private static async Task AdiarAsync(CenarioDaPublicacaoDeChamada cenario, Guid chamada)
    {
        using HttpResponseMessage adiada = await cenario.ProrrogarAsync(
            chamada, new { fimDoEnvio = NovoFim, motivo = "Indisponibilidade do sistema." });
        adiada.StatusCode.Should().Be(HttpStatusCode.Created, await adiada.Content.ReadAsStringAsync());
    }

    private static async Task ConferirResumoAdiadoAsync(HttpResponseMessage lista)
    {
        JsonElement item = (await LerAsync(lista)).EnumerateArray().Should().ContainSingle().Subject;
        item.GetProperty("totalDeConvocados").GetInt32().Should().Be(2);
        item.GetProperty("fimDoEnvio").GetDateTimeOffset().Should().Be(NovoFim);
    }

    private static async Task ConferirAdiamentoSemAutorAsync(HttpResponseMessage detalhe)
    {
        JsonElement adiamento = (await LerAsync(detalhe)).GetProperty("adiamentos").EnumerateArray()
            .Should().ContainSingle().Subject;
        adiamento.EnumerateObject().Select(campo => campo.Name)
            .Should().BeEquivalentTo("fimAnterior", "fimNovo", "motivo", "adiadoEm");
        adiamento.GetProperty("fimNovo").GetDateTimeOffset().Should().Be(NovoFim);
    }

    // A lista vai fora de ordem: a consulta devolve por posição.
    private static async Task<Guid> PublicarAsync(CenarioDaPublicacaoDeChamada cenario, int numero)
    {
        using HttpResponseMessage publicada = await cenario.PublicarAsync(
            Pedido(numero, cenario.Convocado(PrimeiroNumero, 2), cenario.Convocado(SegundoNumero, 1)));
        return (await LerAsync(publicada, HttpStatusCode.Created)).GetProperty("id").GetGuid();
    }

    private static async Task<JsonElement> LerAsync(HttpResponseMessage resposta, HttpStatusCode esperado = HttpStatusCode.OK)
    {
        resposta.StatusCode.Should().Be(esperado, await resposta.Content.ReadAsStringAsync());
        return await resposta.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static async Task<JsonElement> ConvocadoUnicoAsync(HttpResponseMessage resposta) =>
        (await LerAsync(resposta)).EnumerateArray().Should().ContainSingle().Subject;

    private static async Task ConferirRecusaAsync(HttpResponseMessage resposta, HttpStatusCode status, string codigo)
    {
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(status, corpo);
        resposta.Headers.CacheControl!.NoStore.Should().BeTrue();
        (await resposta.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString().Should().Be(codigo);
    }

    private static string Proxima(HttpResponseMessage resposta)
    {
        string cabecalho = string.Join(",", resposta.Headers.GetValues("Link"));
        string proxima = cabecalho.Split(',').Single(parte => parte.Contains("rel=\"next\"", StringComparison.Ordinal));
        return proxima[(proxima.IndexOf('<', StringComparison.Ordinal) + 1)..proxima.IndexOf('>', StringComparison.Ordinal)];
    }

    // Os registros das inscrições exibidas à conta que este teste usa só para isso.
    private static IReadOnlyList<RegistroDecisaoAcesso> Registros(CenarioDaPublicacaoDeChamada cenario) =>
        [.. cenario.Servicos.GetRequiredService<RegistroDeDecisoesDeTeste>().Registrados
            .Where(r => r.AtorContaId == ContaDaConsulta && r.InscricaoId is not null)];
}
