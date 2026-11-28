namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.ModelosFormulario;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Assertions;

using static Unifesspa.UniPlus.Configuracao.IntegrationTests.ModelosFormulario.ModeloFormularioHttp;

/// <summary>
/// O termo e a versão do termo exigido, omitidos ou nulos, são recusados na criação e na atualização do modelo com 422 e o
/// código genérico de obrigatório, cada um no seu campo e junto das demais recusas; o informado que não existe no
/// catálogo segue recusado como versão não encontrada.
/// </summary>
[Collection(ConfiguracaoEndpointCollection.Name)]
public sealed class TermoDoModeloSemVersaoEndpointTests
{
    private readonly ConfiguracaoEndpointFixture _fixture;

    public TermoDoModeloSemVersaoEndpointTests(ConfiguracaoEndpointFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact(DisplayName = "Criar com termo exigido sem o termo e sem a versão recusa os dois campos, cada um no seu")]
    public async Task Criar_TermoSemTermoENemVersao_RecusaOsDois()
    {
        using HttpClient client = _fixture.Factory.CreateClient();

        HttpResponseMessage resposta = await EnviarAsync(client, HttpMethod.Post, Base, Modelo(new { }));

        await RecusaDeCampoObrigatorioNoDominio.ConferirCamposAsync(resposta, "conteudo.termos[0].termo.termoId", "conteudo.termos[0].termo.versaoId");
    }

    [Fact(DisplayName = "Criar com o termo exigido sem o objeto da versão, omitido ou nulo, recusa o termo e a versão")]
    public async Task Criar_TermoSemOObjetoDaVersao_RecusaOsDois()
    {
        using HttpClient client = _fixture.Factory.CreateClient();

        HttpResponseMessage omitido = await EnviarAsync(client, HttpMethod.Post, Base, ModeloComTermo(new { codigo = "LGPD", ordem = 0, regras = RegrasSempre() }));
        HttpResponseMessage nulo = await EnviarAsync(client, HttpMethod.Post, Base, ModeloComTermo(new { codigo = "LGPD", ordem = 0, termo = (object?)null, regras = RegrasSempre() }));

        await RecusaDeCampoObrigatorioNoDominio.ConferirCamposAsync(omitido, "conteudo.termos[0].termo.termoId", "conteudo.termos[0].termo.versaoId");
        await RecusaDeCampoObrigatorioNoDominio.ConferirCamposAsync(nulo, "conteudo.termos[0].termo.termoId", "conteudo.termos[0].termo.versaoId");
    }

    [Fact(DisplayName = "Criar com a versão nula recusa só a versão como obrigatória")]
    public async Task Criar_VersaoNula_RecusaSoAVersao()
    {
        using HttpClient client = _fixture.Factory.CreateClient();

        HttpResponseMessage resposta = await EnviarAsync(client, HttpMethod.Post, Base, Modelo(new { termoId = Guid.NewGuid(), versaoId = (Guid?)null }));

        await RecusaDeCampoObrigatorioNoDominio.ConferirAsync(resposta, "conteudo.termos[0].termo.versaoId");
    }

    [Fact(DisplayName = "Criar com a versão ausente e a obrigatoriedade inválida devolve as duas recusas na mesma resposta")]
    public async Task Criar_VersaoAusenteEObrigatoriedadeInvalida_AcumulaAsDuas()
    {
        using HttpClient client = _fixture.Factory.CreateClient();
        object termo = new { codigo = "LGPD", ordem = 0, termo = new { termoId = Guid.NewGuid() }, regras = new { exibicao = (object?)null, obrigatoriedade = new { tipo = "TALVEZ" } } };

        HttpResponseMessage resposta = await EnviarAsync(client, HttpMethod.Post, Base, ModeloComTermo(termo));

        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        using JsonDocument problema = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        problema.RootElement.GetProperty("errors").EnumerateArray().Select(static e => e.GetProperty("field").GetString())
            .Should().Equal("conteudo.termos[0].termo.versaoId", "conteudo.termos[0].regras.obrigatoriedade");
    }

    [Fact(DisplayName = "Criar com termo e versão informados que não existem no catálogo segue recusado como versão não encontrada")]
    public async Task Criar_VersaoInexistente_ContinuaRecusadaComoNaoEncontrada()
    {
        using HttpClient client = _fixture.Factory.CreateClient();

        HttpResponseMessage resposta = await EnviarAsync(client, HttpMethod.Post, Base, Modelo(new { termoId = Guid.NewGuid(), versaoId = Guid.NewGuid() }));

        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        using JsonDocument problema = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        problema.RootElement.GetProperty("errors").EnumerateArray()
            .Select(static e => (e.GetProperty("field").GetString(), e.GetProperty("code").GetString()))
            .Should().Equal(("conteudo.termos[0].termo.versaoId", "uniplus.configuracao.modelo_formulario.termo_versao_nao_encontrada"));
    }

    [Fact(DisplayName = "Atualizar com termo exigido sem a versão é recusado e não grava o que a edição trazia")]
    public async Task Atualizar_TermoSemVersao_RecusaENaoGrava()
    {
        using HttpClient client = _fixture.Factory.CreateClient();
        Guid id = await CriarAsync(client, ModeloSemTermo());
        object edicao = new
        {
            descritivo = new { nome = "Nome que não deve ficar", descricao = (string?)null, tipoProcessoCodigo = (string?)null },
            conteudo = ConteudoComTermo(new { termoId = Guid.NewGuid() }),
        };

        HttpResponseMessage resposta = await EnviarAsync(client, HttpMethod.Put, $"{Base}/{id}", edicao);

        await RecusaDeCampoObrigatorioNoDominio.ConferirAsync(resposta, "conteudo.termos[0].termo.versaoId");
        (await ObterAsync(client, id))["descritivo"]!["nome"]!.GetValue<string>().Should().NotBe("Nome que não deve ficar");
    }

    private static object Modelo(object versaoDoTermo) => ModeloComTermo(Termo(versaoDoTermo));

    private static object ModeloComTermo(object termo) => new
    {
        codigo = CodigoUnico(),
        declaracao = new { serveAFaseDeInscricao = true, obrigatorio = true },
        descritivo = new { nome = "Inscrição com termo recusado", descricao = (string?)null, tipoProcessoCodigo = (string?)null },
        conteudo = ConteudoComTermos([termo]),
    };

    private static object ModeloSemTermo() => new
    {
        codigo = CodigoUnico(),
        declaracao = new { serveAFaseDeInscricao = true, obrigatorio = true },
        descritivo = new { nome = "Inscrição sem termo", descricao = (string?)null, tipoProcessoCodigo = (string?)null },
        conteudo = ConteudoComTermos([]),
    };

    private static object ConteudoComTermo(object versaoDoTermo) => ConteudoComTermos([Termo(versaoDoTermo)]);

    private static object ConteudoComTermos(object[] termos) =>
        new
        {
            titulo = "Inscrição",
            paginas = new[] { PaginaDeDados(), PaginaDeRevisao() },
            itens = new[] { ItemDeFormaDeConclusao() },
            termos,
            pressupostos = Array.Empty<string>(),
            grupos = Array.Empty<object>(),
        };

    private static object Termo(object versaoDoTermo) => new { codigo = "LGPD", ordem = 0, termo = versaoDoTermo, regras = RegrasSempre() };

    private static object RegrasSempre() => new { exibicao = (object?)null, obrigatoriedade = new { tipo = "SEMPRE" } };

    private static object PaginaDeDados() =>
        new { codigo = "DADOS", ordem = 0, tipo = "SECAO", bloco = (string?)null, apresentacao = new { titulo = "Dados", descricao = (string?)null, aviso = (string?)null } };

    private static object PaginaDeRevisao() =>
        new { codigo = "REVISAO", ordem = 1, tipo = "BLOCO", bloco = "REVISAO_E_ACEITE", apresentacao = new { titulo = "Revisão", descricao = (string?)null, aviso = (string?)null } };

    private static object ItemDeFormaDeConclusao() => new
    {
        fatoCodigo = "FORMA_CONCLUSAO_EM",
        ordem = 0,
        paginaCodigo = "DADOS",
        apresentacao = new { rotulo = "Forma de conclusão do ensino médio", tipoDeCampo = "ESCOLHA_UNICA" },
        regras = new { exibicao = (object?)null, obrigatoriedade = new { tipo = "SEMPRE" }, restricoes = Array.Empty<object>() },
    };
}
