namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// A relação das pessoas de uma análise somando as chamadas da fase, e o alcance de cada unidade, no host real. A heteroidentificação é da
/// unidade da fase e a entrevista é de outra.
/// </summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class IndicacaoDaBancaNasChamadasNoHostTests(CascadingFixture fixture)
{
    private const string PerfilDaIndicacao = "Indicação da banca dos convocados";
    private readonly string _conta = $"unidade.ficticia.{Guid.NewGuid():N}";

    [Fact(DisplayName = "A inscrição em duas chamadas aparece uma vez em cada, a página seguinte continua a lista e o filtro a limita")]
    public async Task Listar_DuasChamadas_UmaLinhaPorConvocacao()
    {
        ConvocadosParaAsBancasDeTeste convocados = await PrepararAsync(
            nameof(Listar_DuasChamadas_UmaLinhaPorConvocacao), UnidadesDeTeste.Cga.OrigemId);
        EnvioAConferir primeira = (await convocados.ConvocarAsync(1)).Single();
        EnvioAConferir segunda = await convocados.ConvocarNovamenteAsync(primeira.InscricaoId);
        string rota = await RotaDaConsultaAsync(convocados, primeira);
        object todas = new { analiseId = convocados.Bancas[0] };

        using HttpResponseMessage pagina = await EnviarAsync(HttpMethod.Post, $"{rota}?limit=1&include_total=true", todas);
        using HttpResponseMessage seguinte = await EnviarAsync(HttpMethod.Post, ProximaPagina(pagina), todas);
        using HttpResponseMessage filtrada = await ConsultarNaChamadaAsync(convocados, rota, segunda);

        pagina.Headers.GetValues("X-Total-Count").Should().Equal("2");
        Guid[] paginadas = [.. await ConvocacoesAsync(pagina), .. await ConvocacoesAsync(seguinte)];
        paginadas.Should().BeEquivalentTo([primeira.ConvocacaoId, segunda.ConvocacaoId]);
        (await ConvocacoesAsync(filtrada)).Should().Equal(segunda.ConvocacaoId);
        (await CorpoAsync(filtrada))[0].GetProperty("chamada").GetProperty("numero").GetInt32().Should().Be(2);
    }

    [Fact(DisplayName = "A análise de outra unidade responde na lista e na indicação como a que não existe")]
    public async Task ListarEIndicar_AnaliseDeOutraUnidade_IgualAInexistente()
    {
        ConvocadosParaAsBancasDeTeste convocados = await PrepararAsync(
            nameof(ListarEIndicar_AnaliseDeOutraUnidade_IgualAInexistente), UnidadesDeTeste.Cga.OrigemId);
        EnvioAConferir pessoa = (await convocados.ConvocarAsync(1)).Single();
        string rota = await convocados.RotaDaChamadaAsync(pessoa.ConvocacaoId);
        Guid inexistente = Guid.CreateVersion7();

        using HttpResponseMessage daOutra = await ConsultarAsync(convocados, pessoa, convocados.Entrevista);
        using HttpResponseMessage semAnalise = await ConsultarAsync(convocados, pessoa, inexistente);
        using HttpResponseMessage indicadaNaOutra = await IndicarAsync(rota, convocados.Entrevista, convocados.Entrevista, pessoa);
        using HttpResponseMessage indicadaSemAnalise = await IndicarAsync(rota, inexistente, convocados.Entrevista, pessoa);

        new[] { daOutra.StatusCode, indicadaNaOutra.StatusCode }.Should()
            .Equal(HttpStatusCode.UnprocessableEntity, HttpStatusCode.UnprocessableEntity);
        (await ErrosAsync(daOutra)).Should().Be(await ErrosAsync(semAnalise));
        (await ErrosAsync(indicadaNaOutra)).Should().Be(await ErrosAsync(indicadaSemAnalise));
        (await convocados.EncaminhamentosAsync(pessoa.ConvocacaoId)).Should().BeEmpty();
    }

    [Fact(DisplayName = "Quem tem a permissão só na unidade da entrevista vê a entrevista e não a heteroidentificação")]
    public async Task Listar_SoNaOutraUnidade_AlcancaSoAEntrevista()
    {
        ConvocadosParaAsBancasDeTeste convocados = await PrepararAsync(
            nameof(Listar_SoNaOutraUnidade_AlcancaSoAEntrevista), UnidadesDeTeste.Ceps.OrigemId);
        EnvioAConferir pessoa = (await convocados.ConvocarAsync(1)).Single();

        using HttpResponseMessage entrevista = await ConsultarAsync(convocados, pessoa, convocados.Entrevista);
        using HttpResponseMessage hetero = await ConsultarAsync(convocados, pessoa, convocados.Bancas[0]);

        (await ConvocacoesAsync(entrevista)).Should().Equal(pessoa.ConvocacaoId);
        hetero.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    [Fact(DisplayName = "O perfil da indicação, sem a consulta de chamadas, lista e indica")]
    public async Task ListarEIndicar_ComOPerfil_SemConsultarChamadas()
    {
        ConvocadosParaAsBancasDeTeste convocados = await PrepararAsync(nameof(ListarEIndicar_ComOPerfil_SemConsultarChamadas));
        string[] permissoes = PerfisDeOperacaoDoRepositorio.PermissoesDo(PerfilDaIndicacao);
        await ConcessoesDeTeste.ConcederPermissoesNaUnidadeAsync(fixture.Factory.Services, _conta, UnidadesDeTeste.Cga.OrigemId, permissoes);
        EnvioAConferir pessoa = (await convocados.ConvocarAsync(1)).Single();
        string rota = await convocados.RotaDaChamadaAsync(pessoa.ConvocacaoId);

        using HttpResponseMessage lista = await ConsultarAsync(convocados, pessoa, convocados.Bancas[0]);
        using HttpResponseMessage indicacao = await IndicarAsync(rota, convocados.Bancas[0], convocados.Bancas[0], pessoa);

        permissoes.Should().NotContain("ingresso:chamadas:consultar");
        (await ConvocacoesAsync(lista)).Should().Equal(pessoa.ConvocacaoId);
        indicacao.StatusCode.Should().Be(HttpStatusCode.Created);
    }

    private async Task<ConvocadosParaAsBancasDeTeste> PrepararAsync(
        string nome, Guid? unidadeDaPermissao = null)
    {
        ConvocadosParaAsBancasDeTeste convocados = await ConvocadosParaAsBancasDeTeste.CriarAsync(
            fixture, nome, entrevistaDeOutraUnidade: true);
        foreach (Guid banca in convocados.Bancas) await convocados.DesignarAsync(banca);
        if (unidadeDaPermissao is { } unidade) await ConcederAsync(unidade);
        return convocados;
    }

    private Task<Guid> ConcederAsync(Guid unidadeId) => ConcessoesDeTeste.ConcederPermissoesNaUnidadeAsync(
        fixture.Factory.Services, _conta, unidadeId, "selecao:bancas:indicar");

    private static async Task<string> RotaDaConsultaAsync(ConvocadosParaAsBancasDeTeste convocados, EnvioAConferir pessoa)
    {
        string fase = ConvocadosParaAsBancasDeTeste.RotaDaFase(await convocados.RotaDaChamadaAsync(pessoa.ConvocacaoId));
        return $"{fase}/convocacoes-da-analise/consulta";
    }

    private async Task<HttpResponseMessage> ConsultarAsync(ConvocadosParaAsBancasDeTeste convocados, EnvioAConferir pessoa, Guid analiseId) =>
        await EnviarAsync(HttpMethod.Post, await RotaDaConsultaAsync(convocados, pessoa), new { analiseId });

    private async Task<HttpResponseMessage> ConsultarNaChamadaAsync(
        ConvocadosParaAsBancasDeTeste convocados, string rota, EnvioAConferir daChamada)
    {
        Guid chamadaId = Guid.Parse((await convocados.RotaDaChamadaAsync(daChamada.ConvocacaoId)).Split('/')[^1]);
        return await EnviarAsync(HttpMethod.Post, rota, new { analiseId = convocados.Bancas[0], chamadaId });
    }

    private Task<HttpResponseMessage> IndicarAsync(string rotaDaChamada, Guid analiseId, Guid bancaId, EnvioAConferir pessoa) =>
        EnviarAsync(HttpMethod.Post, $"{rotaDaChamada}/indicacoes-de-banca",
            new { analiseId, bancaId, convocacaoIds = new[] { pessoa.ConvocacaoId } });

    private async Task<HttpResponseMessage> EnviarAsync(HttpMethod metodo, string rota, object? corpo = null)
    {
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpRequestMessage pedido = new(metodo, new Uri(rota, UriKind.Relative));
        if (corpo is not null) pedido.Content = JsonContent.Create(corpo);
        if (corpo is not null) pedido.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.NewGuid().ToString());
        pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, _conta);
        return await cliente.SendAsync(pedido);
    }

    private static string ProximaPagina(HttpResponseMessage resposta)
    {
        string proxima = string.Join(",", resposta.Headers.GetValues("Link")).Split(',').Select(static parte => parte.Trim())
            .Single(static parte => parte.EndsWith("rel=\"next\"", StringComparison.Ordinal));
        int inicio = proxima.IndexOf('<', StringComparison.Ordinal) + 1;
        return new Uri(proxima[inicio..proxima.IndexOf('>', StringComparison.Ordinal)], UriKind.Absolute).PathAndQuery;
    }

    private static async Task<Guid[]> ConvocacoesAsync(HttpResponseMessage lista)
    {
        lista.StatusCode.Should().Be(HttpStatusCode.OK);
        return [.. (await CorpoAsync(lista)).EnumerateArray().Select(static item => item.GetProperty("convocacaoId").GetGuid())];
    }

    private static async Task<string> ErrosAsync(HttpResponseMessage recusada) => (await CorpoAsync(recusada)).GetProperty("errors").GetRawText();

    private static async Task<JsonElement> CorpoAsync(HttpResponseMessage resposta)
    {
        using JsonDocument documento = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        return documento.RootElement.Clone();
    }
}
