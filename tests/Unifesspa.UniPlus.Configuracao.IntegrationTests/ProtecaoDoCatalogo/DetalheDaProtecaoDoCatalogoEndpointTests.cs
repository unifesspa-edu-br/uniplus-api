namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.ProtecaoDoCatalogo;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Autorizacao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Application.Permissoes;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Configuracao.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
/// <summary>
/// O dado de sistema e o dado semeado no circuito da proteção do catálogo e o detalhe do item que o Representante do
/// controlador lê para decidir, pelo host real (ADR-0153).
/// </summary>
[Collection(ConfiguracaoEndpointCollection.Name)]
public sealed class DetalheDaProtecaoDoCatalogoEndpointTests : ProtecaoDoCatalogoTestBase
{
    public DetalheDaProtecaoDoCatalogoEndpointTests(ConfiguracaoEndpointFixture fixture)
        : base(fixture)
    {
    }

    [Fact(DisplayName = "No dado de sistema a hipótese legal se edita e o deixa pendente; o domínio continua travado")]
    public async Task DadoDeSistema_ProtecaoEditavelEDefinicaoTravada()
    {
        using HttpClient client = Fixture.Factory.CreateClient();
        JsonElement original = await ObterDadoAsync(client, IdDeQuilombola);

        HttpResponseMessage travada = await EnviarAsync(client, HttpMethod.Put, $"{Dados}/{IdDeQuilombola}/definicao", DefinicaoDe(original, dominio: "TEXTO"));
        travada.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await travada.Content.ReadAsStringAsync()).Should().Contain("definicao_do_dado_de_sistema_travada");

        HttpResponseMessage editada = await EnviarAsync(client, HttpMethod.Put, $"{Dados}/{IdDeQuilombola}/definicao", DefinicaoDe(original, hipoteseLegal: "EXERCICIO_REGULAR_DE_DIREITOS"));
        editada.StatusCode.Should().Be(HttpStatusCode.NoContent);
        JsonElement depois = await ObterDadoAsync(client, IdDeQuilombola);
        (ProtecaoDoDado(depois).GetProperty("hipoteseLegal").GetProperty("codigo").GetString(), ProtecaoDoDado(depois).GetProperty("aprovacao").GetProperty("situacao").GetProperty("codigo").GetString()).Should().Be(("EXERCICIO_REGULAR_DE_DIREITOS", "PENDENTE"));

        (await EnviarAsync(client, HttpMethod.Put, $"{Dados}/{IdDeQuilombola}/definicao", DefinicaoDe(original))).StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [Fact(DisplayName = "O aceite da recomendação aprova o dado semeado com a classificação indicada, sem mudar o código")]
    public async Task DadoSemeado_AceitaARecomendacao()
    {
        await TornarCarolineRepresentanteAsync();
        using HttpClient client = Fixture.Factory.CreateClient();
        JsonElement original = await ObterDadoAsync(client, IdDeQuilombola);
        try
        {
            await MudarSituacaoDeQuilombolaAsync("PENDENTE");
            await AceitarRecomendacaoAsync(client);
        }
        finally
        {
            await RestaurarQuilombolaAsync(client, original);
        }
    }

    private static async Task AceitarRecomendacaoAsync(HttpClient client)
    {
        (await SolicitarAsync(client, "DADO_DO_CANDIDATO", IdDeQuilombola)).StatusCode.Should().Be(HttpStatusCode.OK);

        (await DecidirAsync(client, "DADO_DO_CANDIDATO", IdDeQuilombola, "AJUSTE_RECOMENDADO", "PESSOAL")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await EnviarAsync(client, HttpMethod.Post, $"{Dados}/{IdDeQuilombola}/aceite-da-recomendacao")).StatusCode.Should().Be(HttpStatusCode.NoContent);

        JsonElement aceito = await ObterDadoAsync(client, IdDeQuilombola);
        (aceito.GetProperty("codigo").GetString(), ProtecaoDoDado(aceito).GetProperty("classificacao").GetProperty("codigo").GetString(), ProtecaoDoDado(aceito).GetProperty("aprovacao").GetProperty("situacao").GetProperty("codigo").GetString())
            .Should().Be(("QUILOMBOLA", "PESSOAL", "APROVADA"));
    }

    private async Task RestaurarQuilombolaAsync(HttpClient client, JsonElement original)
    {
        try
        {
            (await EnviarAsync(client, HttpMethod.Put, $"{Dados}/{IdDeQuilombola}/definicao", DefinicaoDe(original))).StatusCode.Should().Be(HttpStatusCode.NoContent);
        }
        finally
        {
            await MudarSituacaoDeQuilombolaAsync("APROVADA");
        }
    }

    // A preparação comum deixa o catálogo semeado aprovado; este teste precisa solicitá-lo e devolvê-lo aprovado.
    private async Task MudarSituacaoDeQuilombolaAsync(string situacao)
    {
        await using AsyncServiceScope escopo = Fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext contexto = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        await contexto.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE configuracao.dados_do_candidato SET protecao_situacao = {situacao} WHERE id = {IdDeQuilombola}");
    }

    [Fact(DisplayName = "O detalhe do dado traz o que ele é, no tipo de mídia do detalhe")]
    public async Task Detalhe_DoDado_OQueEle()
    {
        using HttpClient client = Fixture.Factory.CreateClient();
        Guid id = await DadoComValoresAsync(client);

        HttpResponseMessage resposta = await EnviarAsync(client, HttpMethod.Get, $"{Base}/dados/{id}");

        resposta.StatusCode.Should().Be(HttpStatusCode.OK);
        resposta.Content.Headers.ContentType!.MediaType.Should().Be("application/vnd.uniplus.protecao-do-catalogo-detalhe.v1+json");
        JsonElement detalhe = await resposta.Content.ReadFromJsonAsync<JsonElement>();
        (detalhe.GetProperty("tipo").GetString(), detalhe.GetProperty("nome").GetString(), detalhe.GetProperty("descricao").GetString())
            .Should().Be(("DADO_DO_CANDIDATO", "Identidade de gênero", "Como a pessoa se identifica."));
        (detalhe.GetProperty("classificacaoProtecao").GetProperty("codigo").GetString(), detalhe.GetProperty("aprovacao").GetProperty("situacao").GetProperty("codigo").GetString()).Should().Be(("SENSIVEL", "PENDENTE"));
        detalhe.GetProperty("tipoDocumento").ValueKind.Should().Be(JsonValueKind.Null);
    }

    [Fact(DisplayName = "O detalhe do dado traz o domínio e só os valores ativos, na ordem")]
    public async Task Detalhe_DoDado_ValoresAtivosNaOrdem()
    {
        using HttpClient client = Fixture.Factory.CreateClient();
        Guid id = await DadoComValoresAsync(client);

        JsonElement dado = (await (await EnviarAsync(client, HttpMethod.Get, $"{Base}/dados/{id}")).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("dado");

        (dado.GetProperty("dominio").GetProperty("codigo").GetString(), dado.GetProperty("cardinalidade").GetProperty("codigo").GetString(), dado.GetProperty("semeadoPeloSistema").GetBoolean())
            .Should().Be(("OPCAO", "VALOR_UNICO", false));
        dado.GetProperty("valores").EnumerateArray().Select(v => v.GetProperty("codigo").GetString()).Should().Equal("MULHER", "OUTRA");
        dado.GetProperty("valores")[0].GetProperty("orientacao").GetString().Should().Be("Escolha conforme se identifica.");
    }

    [Fact(DisplayName = "O detalhe do tipo de documento traz o que é pedido ao candidato")]
    public async Task Detalhe_DoTipoDeDocumento()
    {
        await TornarCarolineRepresentanteAsync();
        using HttpClient client = Fixture.Factory.CreateClient();
        Guid id = await CadastrarAsync(client, Tipos, NovoTipoDetalhado());

        HttpResponseMessage resposta = await EnviarAsync(client, HttpMethod.Get, $"{Base}/tipos-documento/{id}");

        resposta.StatusCode.Should().Be(HttpStatusCode.OK);
        JsonElement detalhe = await resposta.Content.ReadFromJsonAsync<JsonElement>();
        (detalhe.GetProperty("tipo").GetString(), detalhe.GetProperty("descricao").GetString(), detalhe.GetProperty("aprovacao").GetProperty("situacao").GetProperty("codigo").GetString())
            .Should().Be(("TIPO_DOCUMENTO", "Laudo que atesta a condição de saúde.", "PENDENTE"));
        detalhe.GetProperty("dado").ValueKind.Should().Be(JsonValueKind.Null);
        JsonElement tipo = detalhe.GetProperty("tipoDocumento");
        (tipo.GetProperty("categoria").GetString(), tipo.GetProperty("tamanhoMaximoBytes").GetInt32()).Should().Be(("SAUDE", 5 * 1024 * 1024));
        tipo.GetProperty("formatosAceitos").EnumerateArray().Select(static formato => formato.GetString()).Should().Equal("PDF");
    }

    [Theory(DisplayName = "O detalhe de item inexistente responde 404 com o código do cadastro procurado")]
    [InlineData("tipos-documento", "tipo_documento")]
    [InlineData("dados", "dado_candidato")]
    public async Task Detalhe_Inexistente_Retorna404(string cadastro, string assunto)
    {
        await TornarCarolineRepresentanteAsync();
        using HttpClient client = Fixture.Factory.CreateClient();

        using HttpResponseMessage resposta = await EnviarAsync(client, HttpMethod.Get, $"{Base}/{cadastro}/{Guid.NewGuid()}");

        await RespostaDeNaoEncontrado.ConferirAsync(resposta, $"uniplus.configuracao.{assunto}.nao_encontrado");
    }

    [Fact(DisplayName = "O detalhe de cadastro que não é da fila responde 404")]
    public async Task Detalhe_CadastroForaDaFila_Retorna404()
    {
        await TornarCarolineRepresentanteAsync();
        using HttpClient client = Fixture.Factory.CreateClient();

        (await EnviarAsync(client, HttpMethod.Get, $"{Base}/outro-cadastro/{Guid.NewGuid()}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact(DisplayName = "Quem mantém os cadastros, mas não é Representante do controlador, recebe 403 no detalhe")]
    public async Task Detalhe_SemPermissaoDeAprovar_Retorna403()
    {
        await TornarCarolineRepresentanteAsync();
        await TornarPauloMantenedorAsync(
            PermissaoConfiguracao.TiposDocumentoManter.Codigo, PermissaoConfiguracao.DadosCandidatoManter.Codigo, PermissaoConfiguracao.DadosCandidatoConsultar.Codigo);
        using HttpClient client = Fixture.Factory.CreateClient();
        Guid id = await CadastrarTipoAsync(client, "INTERNO");

        HttpResponseMessage resposta = await EnviarComoPauloAsync(client, HttpMethod.Get, $"{Base}/tipos-documento/{id}");

        resposta.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    private static async Task<Guid> CadastrarAsync(HttpClient client, string rota, object corpo)
    {
        HttpResponseMessage criar = await EnviarAsync(client, HttpMethod.Post, rota, corpo);
        criar.StatusCode.Should().Be(HttpStatusCode.Created);
        return await criar.Content.ReadFromJsonAsync<Guid>();
    }

    // O dado sensível com os valores MULHER e OUTRA ativos e o valor ANTIGA excluído.
    private async Task<Guid> DadoComValoresAsync(HttpClient client)
    {
        await TornarCarolineRepresentanteAsync();
        Guid id = await CadastrarAsync(client, Dados, NovoDadoSensivel());
        (await EnviarAsync(client, HttpMethod.Post, $"{Dados}/{id}/valores", new { codigo = "OUTRA", descricao = "Outra", ordem = 1 })).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await EnviarAsync(client, HttpMethod.Post, $"{Dados}/{id}/valores", new { codigo = "MULHER", descricao = "Mulher", ordem = 0, orientacao = "Escolha conforme se identifica." })).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await EnviarAsync(client, HttpMethod.Post, $"{Dados}/{id}/valores", new { codigo = "ANTIGA", descricao = "Antiga", ordem = 2 })).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await EnviarAsync(client, HttpMethod.Delete, $"{Dados}/{id}/valores/ANTIGA")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        return id;
    }

    private static object NovoDadoSensivel() => new
    {
        codigo = $"DADO_{Guid.NewGuid().ToString("N")[..12].ToUpperInvariant()}",
        nome = "Identidade de gênero",
        descricao = "Como a pessoa se identifica.",
        dominio = "OPCAO",
        cardinalidade = "VALOR_UNICO",
        fonteValores = "CATALOGO",
        pontoResolucao = "INSCRICAO",
        escopo = "CANDIDATO",
        classificacaoProtecao = "SENSIVEL",
        finalidadeTratamento = "Verificação dos requisitos do processo seletivo.",
        hipoteseLegal = "CUMPRIMENTO_OBRIGACAO_LEGAL",
    };

    private static object NovoTipoDetalhado() => new
    {
        codigo = $"TIPO_{Guid.NewGuid().ToString("N")[..12].ToUpperInvariant()}",
        nome = "Laudo médico complementar",
        descricao = "Laudo que atesta a condição de saúde.",
        categoria = "SAUDE",
        formatosAceitos = new[] { "PDF" },
        tamanhoMaximoBytes = 5 * 1024 * 1024,
        classificacaoProtecao = "SENSIVEL",
        finalidadeTratamento = "Comprovação documental do candidato.",
        hipoteseLegal = "CUMPRIMENTO_OBRIGACAO_LEGAL",
    };
}
