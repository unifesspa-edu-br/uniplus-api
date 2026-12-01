namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net.Http.Headers;
using System.Text;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Assertions;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;

/// <summary>
/// O texto obrigatório omitido ou nulo na classificação, nas regras de derivação, nas opções declaradas e na aplicação de
/// modelo de formulário chega ao domínio e é recusado com 422, no campo do pedido, junto das demais recusas do mesmo pedido.
/// </summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class CamposDeTextoObrigatoriosDaConfiguracaoEndpointTests(CascadingFixture fixture)
{
    private const string Raiz = "/api/selecao/processos-seletivos/";
    private const string Obrigatorio = "uniplus.validacao.obrigatorio";

    [Theory(DisplayName = "A classificação sem a regra de cálculo, omitida, nula, vazia ou só com espaços, é recusada no campo, junto da ordem de alocação ausente")]
    [InlineData("")]
    [InlineData(""" "regraCalculoCodigo": null, "regraCalculoVersao": null, """)]
    [InlineData(""" "regraCalculoCodigo": "", "regraCalculoVersao": "", """)]
    [InlineData(""" "regraCalculoCodigo": "   ", "regraCalculoVersao": "   ", """)]
    public async Task Classificacao_SemAsRegras_RecusaOsCampos(string regraDeCalculo)
    {
        string corpo = $$"""{ {{regraDeCalculo}} "regrasEliminacao": [], "baseadoEmEnem": false }""";

        using HttpResponseMessage resposta = await EnviarAsync(HttpMethod.Put, "classificacao", corpo);

        await RecusaDeCampoObrigatorioNoDominio.ConferirRecusasAsync(
            resposta,
            ("regraCalculoCodigo", Obrigatorio),
            ("regraCalculoVersao", Obrigatorio),
            ("regraOrdemAlocacaoCodigo", Obrigatorio),
            ("regraOrdemAlocacaoVersao", Obrigatorio));
    }

    [Theory(DisplayName = "A configuração de derivação sem o código do dado, omitido, nulo, vazio ou só com espaços, é recusada no campo com o código próprio")]
    [InlineData("""[{ "regras": [{ "ordem": 0, "contribui": "AC" }] }]""")]
    [InlineData("""[{ "codigoDado": null, "regras": [{ "ordem": 0, "contribui": "AC" }] }]""")]
    [InlineData("""[{ "codigoDado": "", "regras": [{ "ordem": 0, "contribui": "AC" }] }]""")]
    [InlineData("""[{ "codigoDado": "   ", "regras": [{ "ordem": 0, "contribui": "AC" }] }]""")]
    public async Task Derivacao_SemOCodigoDoDado_RecusaOCampo(string corpo)
    {
        using HttpResponseMessage resposta = await EnviarAsync(HttpMethod.Put, "regras-derivacao", corpo);

        await RecusaDeCampoObrigatorioNoDominio.ConferirRecusasAsync(
            resposta, ("configuracoes[0].codigoDado", "uniplus.selecao.configuracao_derivacao_dado.codigo_dado_obrigatorio"));
    }

    [Theory(DisplayName = "A opção sem código e sem rótulo, omitidos, nulos ou vazios, é recusada nos dois campos com os códigos próprios")]
    [InlineData("""{ "opcoes": [{ }] }""")]
    [InlineData("""{ "opcoes": [{ "codigo": null, "rotulo": null }] }""")]
    [InlineData("""{ "opcoes": [{ "codigo": "", "rotulo": "" }] }""")]
    public async Task Opcao_SemCodigoNemRotulo_RecusaOsCampos(string corpo)
    {
        using HttpResponseMessage resposta = await EnviarAsync(HttpMethod.Put, "dados/EDICOES_DO_ENEM/opcoes", corpo, enem: true);

        await RecusaDeCampoObrigatorioNoDominio.ConferirRecusasAsync(
            resposta,
            ("opcoes[0].codigo", "uniplus.selecao.opcoes_do_dado.codigo_invalido"),
            ("opcoes[0].rotulo", "uniplus.selecao.opcoes_do_dado.rotulo_invalido"));
    }

    [Fact(DisplayName = "A opção sem código e sem rótulo, em dado cuja fonte não é o processo, é recusada nos dois campos e no dado")]
    public async Task Opcao_EmDadoDeFonteDoCatalogo_RecusaOsCamposEODado()
    {
        using HttpResponseMessage resposta = await EnviarAsync(HttpMethod.Put, "dados/CATEGORIA_RENDA_MEMBRO_FAMILIA/opcoes", """{ "opcoes": [{ }] }""");

        await RecusaDeCampoObrigatorioNoDominio.ConferirRecusasAsync(
            resposta,
            ("opcoes[0].codigo", "uniplus.selecao.opcoes_do_dado.codigo_invalido"),
            ("opcoes[0].rotulo", "uniplus.selecao.opcoes_do_dado.rotulo_invalido"),
            ("dadoCodigo", "uniplus.selecao.opcoes_do_dado.origem_das_opcoes_incompativel"));
    }

    [Theory(DisplayName = "A aplicação do modelo sem o código do formulário, omitido, nulo, vazio ou só com espaços, é recusada junto do modelo inexistente")]
    [InlineData("""{ "modeloId": "00000000-0000-7000-8000-000000000001" }""")]
    [InlineData("""{ "modeloId": "00000000-0000-7000-8000-000000000001", "formularioCodigo": null }""")]
    [InlineData("""{ "modeloId": "00000000-0000-7000-8000-000000000001", "formularioCodigo": "" }""")]
    [InlineData("""{ "modeloId": "00000000-0000-7000-8000-000000000001", "formularioCodigo": "   " }""")]
    public async Task AplicarModelo_SemOCodigoDoFormulario_AcumulaComOModelo(string corpo)
    {
        using HttpResponseMessage resposta = await EnviarAsync(
            HttpMethod.Post, "formularios/aplicacoes-de-modelo", corpo, "/api/selecao/admin/processos-seletivos/");

        await RecusaDeCampoObrigatorioNoDominio.ConferirRecusasAsync(
            resposta,
            ("formularioCodigo", "uniplus.selecao.formulario_processo.codigo_obrigatorio"),
            ("modeloId", "uniplus.selecao.aplicacao_de_modelo.modelo_inexistente"));
    }

    [Theory(DisplayName = "A distribuição sem a regra de distribuição, omitida, nula, vazia ou só com espaços, é recusada no campo da configuração")]
    [InlineData("")]
    [InlineData(""" "regraDistribuicaoCodigo": null, "regraDistribuicaoVersao": null, """)]
    [InlineData(""" "regraDistribuicaoCodigo": "", "regraDistribuicaoVersao": "", """)]
    [InlineData(""" "regraDistribuicaoCodigo": "   ", "regraDistribuicaoVersao": "   ", """)]
    public async Task Distribuicao_SemARegra_RecusaOsCampos(string regra)
    {
        string corpo = $$"""[{ "ofertaCursoId": "00000000-0000-7000-8000-000000000002", "vagasOfertadasBase": 10, {{regra}} "modalidadeIds": [], "quadro": [] }]""";

        using HttpResponseMessage resposta = await EnviarAsync(HttpMethod.Put, "distribuicao-vagas", corpo);

        await RecusaDeCampoObrigatorioNoDominio.ConferirRecusasAsync(
            resposta,
            ("distribuicaoVagas[0].regraDistribuicaoCodigo", Obrigatorio),
            ("distribuicaoVagas[0].regraDistribuicaoVersao", Obrigatorio));
    }

    [Theory(DisplayName = "A regra de eliminação sem código e sem versão, omitidos, nulos ou em branco, é recusada nos dois campos do item, junto da ordem de alocação ausente")]
    [InlineData("{ }")]
    [InlineData("""{ "regraCodigo": null, "regraVersao": null }""")]
    [InlineData("""{ "regraCodigo": "   ", "regraVersao": "" }""")]
    public async Task Classificacao_RegraDeEliminacaoSemIdentificacao_RecusaOsCampos(string regra)
    {
        string corpo = $$"""{ "regraCalculoCodigo": "FORMULA_MEDIA_PONDERADA", "regraCalculoVersao": "v1", "regrasEliminacao": [{{regra}}], "baseadoEmEnem": false }""";

        using HttpResponseMessage resposta = await EnviarAsync(HttpMethod.Put, "classificacao", corpo);

        await RecusaDeCampoObrigatorioNoDominio.ConferirRecusasAsync(
            resposta,
            ("regraOrdemAlocacaoCodigo", Obrigatorio),
            ("regraOrdemAlocacaoVersao", Obrigatorio),
            ("regrasEliminacao[0].regraCodigo", Obrigatorio),
            ("regrasEliminacao[0].regraVersao", Obrigatorio));
    }

    private async Task<HttpResponseMessage> EnviarAsync(HttpMethod metodo, string recurso, string corpo, string raiz = Raiz, bool enem = false)
    {
        Guid processoId = await SemearAsync(enem);
        using HttpRequestMessage request = new(metodo, new Uri($"{raiz}{processoId}/{recurso}", UriKind.Relative))
        {
            Content = new StringContent(corpo, Encoding.UTF8, "application/json"),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        request.Headers.TryAddWithoutValidation(TestAuthHandler.RolesHeader, "plataforma-admin");
        request.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.CreateVersion7().ToString("N"));

        using HttpClient client = fixture.Factory.CreateClient();
        return await client.SendAsync(request);
    }

    private async Task<Guid> SemearAsync(bool enem)
    {
        await using AsyncServiceScope scope = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = scope.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        string nome = $"Texto obrigatório {Guid.CreateVersion7()}";
        (Domain.Entities.ProcessoSeletivo processo, _) = enem
            ? await ProcessoSeletivoEnemComCalculoLocalSeeder.SemearAsync(db, nome, ofertaComGrupo: true)
            : await ProcessoSeletivoPublicavelSeeder.SemearAsync(db, new OpcoesDoProcessoSeletivoPublicavel { Nome = nome });
        return processo.Id;
    }
}
