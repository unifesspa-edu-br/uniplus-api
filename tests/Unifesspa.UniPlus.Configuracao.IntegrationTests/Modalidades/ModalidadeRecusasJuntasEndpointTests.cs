namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.Modalidades;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Configuracao.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.Monolito.Persistencia;

/// <summary>
/// Cadastro e atualização de modalidade que juntam todas as recusas numa só resposta, na ordem: campo e regra de
/// aplicabilidade, referência inexistente (422) e, por último, os conflitos (409). Cada teste compara o status e a
/// sequência completa de campo e código de erro.
/// </summary>
[Collection(ConfiguracaoEndpointCollection.Name)]
public sealed class ModalidadeRecusasJuntasEndpointTests
{
    private const string Raiz = "/api/configuracao/admin/modalidades";
    private const string Prefixo = "uniplus.configuracao.modalidade.";
    private const string CodigoJaExiste = Prefixo + "codigo_ja_existe";
    private const string NomeJaExiste = Prefixo + "nome_ja_existe";
    private const string CodigoReservado = Prefixo + "criacao_bloqueada_codigo_protegido";
    private const string RegraNaoCitavel = Prefixo + "regra_cita_dado_nao_citavel";
    private const string ReferenciaInexistente = Prefixo + "referencia_inexistente_ou_inativa";

    private static readonly (string Campo, string Codigo)[] RegraAntesDaCoerencia =
    [
        ("regraDeAplicabilidade[0]", "uniplus.clausula_dnf.clausula_vazia"),
        ("composicaoOrigem", Prefixo + "origem_obrigatoria_para_retirada_de_outra_modalidade"),
        ("remanejamento.regra", Prefixo + "natureza_remanejamento_incoerente"),
    ];

    private static readonly object[] RegraComDadoDeTexto =
    [
        new object[]
        {
            new { dado = "OPTOU_PELAS_COTAS_DA_LEI", operador = "IGUAL", valor = true },
            new { dado = "NOME", operador = "IGUAL", valor = "VALOR_DE_TESTE" },
        },
    ];

    private static readonly object[] RegraDaCota =
        [new object[] { new { dado = "OPTOU_PELAS_COTAS_DA_LEI", operador = "IGUAL", valor = true } }];

    private static readonly object[] RegraDaAcaoAfirmativa =
        [new object[] { new { dado = "OPTOU_PELAS_COTAS_DA_LEI", operador = "IGUAL", valor = false } }];

    private readonly ConfiguracaoEndpointFixture _fixture;

    public ModalidadeRecusasJuntasEndpointTests(ConfiguracaoEndpointFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact(DisplayName = "POST com código e nome já usados retorna 409 com as duas recusas, código primeiro")]
    public async Task Criar_CodigoENomeRepetidos_Retorna409ComAsDuasRecusas()
    {
        using HttpClient client = _fixture.Factory.CreateClient();
        (string codigo, string nome) = await CadastrarCotaAsync(client);

        HttpResponseMessage resposta = await EnviarAsync(client, HttpMethod.Post, Raiz, Cota(codigo, nome));

        await ConferirAsync(resposta, HttpStatusCode.Conflict, ("codigo", CodigoJaExiste), ("nome", NomeJaExiste));
    }

    [Fact(DisplayName = "POST com código reservado ao catálogo legal fixo e nome já usado retorna 409 com as duas recusas")]
    public async Task Criar_CodigoReservadoENomeRepetido_Retorna409ComAsDuasRecusas()
    {
        using HttpClient client = _fixture.Factory.CreateClient();
        (_, string nome) = await CadastrarCotaAsync(client);

        HttpResponseMessage resposta = await EnviarAsync(client, HttpMethod.Post, Raiz, Cota("LB_PPI", nome));

        await ConferirAsync(resposta, HttpStatusCode.Conflict, ("codigo", CodigoReservado), ("nome", NomeJaExiste));
    }

    [Fact(DisplayName = "POST com regra de aplicabilidade recusada e nome já usado retorna 422, a regra primeiro")]
    public async Task Criar_RegraRecusadaENomeRepetido_Retorna422ComARegraPrimeiro()
    {
        using HttpClient client = _fixture.Factory.CreateClient();
        (_, string nome) = await CadastrarCotaAsync(client);

        HttpResponseMessage resposta = await EnviarAsync(
            client, HttpMethod.Post, Raiz, Cota(CodigoUnico(), nome, RegraComDadoDeTexto));

        await ConferirAsync(
            resposta, HttpStatusCode.UnprocessableEntity,
            ("regraDeAplicabilidade[0][1].dado", RegraNaoCitavel), ("nome", NomeJaExiste));
    }

    [Fact(DisplayName = "POST com referência inexistente e nome já usado retorna 422, a referência primeiro")]
    public async Task Criar_ReferenciaInexistenteENomeRepetido_Retorna422ComAReferenciaPrimeiro()
    {
        using HttpClient client = _fixture.Factory.CreateClient();
        (_, string nome) = await CadastrarCotaAsync(client);

        HttpResponseMessage resposta = await EnviarAsync(client, HttpMethod.Post, Raiz, AcaoAfirmativaComDestinoInexistente(nome));

        await ConferirAsync(
            resposta, HttpStatusCode.UnprocessableEntity,
            ("remanejamento.destino", ReferenciaInexistente), ("nome", NomeJaExiste));
    }

    [Fact(DisplayName = "PUT com nome de outra modalidade e regra recusada retorna 422 com as duas recusas e não grava nada")]
    public async Task Atualizar_RegraRecusadaENomeRepetido_Retorna422ENaoGrava()
    {
        using HttpClient client = _fixture.Factory.CreateClient();
        (_, string nomeDaOutra) = await CadastrarCotaAsync(client);
        (_, string nomeAnterior, Guid id) = await CadastrarCotaComIdAsync(client);

        HttpResponseMessage resposta = await EnviarAsync(
            client, HttpMethod.Put, $"{Raiz}/{id}", CotaParaAtualizar(id, nomeDaOutra, RegraComDadoDeTexto));

        await ConferirAsync(
            resposta, HttpStatusCode.UnprocessableEntity,
            ("regraDeAplicabilidade[0][1].dado", RegraNaoCitavel), ("nome", NomeJaExiste));
        (await LerNomeAsync(client, id)).Should().Be(nomeAnterior);
    }

    [Fact(DisplayName = "PUT de modalidade inexistente soma campo, regra e aviso")]
    public async Task Atualizar_IdInexistenteComCorpoInvalido_SomaAsRecusas()
    {
        using HttpClient client = _fixture.Factory.CreateClient();
        Guid idInexistente = Guid.NewGuid();
        using HttpResponseMessage resposta = await EnviarAsync(
            client, HttpMethod.Put, $"{Raiz}/{idInexistente}", CotaParaAtualizar(idInexistente, string.Empty, RegraComDadoDeTexto));
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        using JsonDocument doc = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        doc.RootElement.GetProperty("code").GetString().Should().Be("uniplus.configuracao.modalidade.nome_obrigatorio");
        doc.RootElement.GetProperty("errors").EnumerateArray()
            .Select(e => (e.TryGetProperty("field", out JsonElement campo) ? campo.GetString() : null, e.GetProperty("code").GetString()))
            .Should().Equal(("nome", Prefixo + "nome_obrigatorio"), ("regraDeAplicabilidade[0][1].dado", RegraNaoCitavel),
                (null, Prefixo + "nao_encontrada"));
    }

    [Fact(DisplayName = "POST com regra malformada e coerência recusada retorna 422 com a regra antes da coerência")]
    public async Task Criar_RegraMalformadaECoerenciaRecusada_Retorna422ComARegraAntes()
    {
        using HttpClient client = _fixture.Factory.CreateClient();

        HttpResponseMessage resposta = await EnviarAsync(
            client, HttpMethod.Post, Raiz, RegraMalformadaComCoerenciaRecusada(("codigo", CodigoUnico())));

        await ConferirAsync(resposta, HttpStatusCode.UnprocessableEntity, [.. RegraAntesDaCoerencia]);
    }

    [Fact(DisplayName = "PUT com regra malformada e coerência recusada retorna 422 com a regra antes da coerência")]
    public async Task Atualizar_RegraMalformadaECoerenciaRecusada_Retorna422ComARegraAntes()
    {
        using HttpClient client = _fixture.Factory.CreateClient();
        (_, _, Guid id) = await CadastrarCotaComIdAsync(client);

        HttpResponseMessage resposta = await EnviarAsync(
            client, HttpMethod.Put, $"{Raiz}/{id}", RegraMalformadaComCoerenciaRecusada(("id", id)));

        await ConferirAsync(resposta, HttpStatusCode.UnprocessableEntity, [.. RegraAntesDaCoerencia]);
    }

    [Fact(DisplayName = "PUT só com o nome de outra modalidade retorna 409 com a recusa do nome e não grava nada")]
    public async Task Atualizar_SoNomeRepetido_Retorna409ENaoGrava()
    {
        using HttpClient client = _fixture.Factory.CreateClient();
        (_, string nomeDaOutra) = await CadastrarCotaAsync(client);
        (_, string nomeAnterior, Guid id) = await CadastrarCotaComIdAsync(client);

        HttpResponseMessage resposta = await EnviarAsync(
            client, HttpMethod.Put, $"{Raiz}/{id}", CotaParaAtualizar(id, nomeDaOutra, RegraDaCota));

        await ConferirAsync(resposta, HttpStatusCode.Conflict, ("nome", NomeJaExiste));
        (await LerNomeAsync(client, id)).Should().Be(nomeAnterior);
    }

    [Fact(DisplayName = "Dois POST com o mesmo nome, ambos já conferidos antes de gravar: um 201, um 409 de nome repetido e uma só modalidade")]
    public async Task Criar_MesmoNomeAoMesmoTempo_UmaCriaEAOutraRecebe409()
    {
        string nome = NomeUnico();
        BarreiraDaConsultaDeNomeDeModalidade barreira = new(participantes: 2);

        HttpResponseMessage[] respostas = await EnviarJuntasComBarreiraAsync(
            barreira,
            (HttpMethod.Post, Raiz, Cota(CodigoUnico(), nome)),
            (HttpMethod.Post, Raiz, Cota(CodigoUnico(), nome)));

        barreira.Chegadas.Should().Be(2);
        respostas.Select(static r => (int)r.StatusCode).Order().Should().Equal(201, 409);
        HttpResponseMessage recusada = respostas.Single(static r => r.StatusCode == HttpStatusCode.Conflict);
        await ConferirAsync(recusada, HttpStatusCode.Conflict, ("nome", NomeJaExiste));
        (await ContarModalidadesComNomeAsync(nome)).Should().Be(1);
    }

    [Fact(DisplayName = "Dois PUT de modalidades diferentes para o mesmo nome novo, ambos já conferidos antes de gravar: um 204, um 409 e uma só modalidade com ele")]
    public async Task Atualizar_MesmoNomeNovoAoMesmoTempo_UmAtualizaEAOutraRecebe409()
    {
        (Guid idA, Guid idB) = await CadastrarDuasCotasAsync();
        string nomeNovo = NomeUnico();
        BarreiraDaConsultaDeNomeDeModalidade barreira = new(participantes: 2);

        HttpResponseMessage[] respostas = await EnviarJuntasComBarreiraAsync(
            barreira,
            (HttpMethod.Put, $"{Raiz}/{idA}", CotaParaAtualizar(idA, nomeNovo, RegraDaCota)),
            (HttpMethod.Put, $"{Raiz}/{idB}", CotaParaAtualizar(idB, nomeNovo, RegraDaCota)));

        barreira.Chegadas.Should().Be(2);
        respostas.Select(static r => (int)r.StatusCode).Order().Should().Equal(204, 409);
        HttpResponseMessage recusada = respostas.Single(static r => r.StatusCode == HttpStatusCode.Conflict);
        await ConferirAsync(recusada, HttpStatusCode.Conflict, ("nome", NomeJaExiste));
        (await ContarModalidadesComNomeAsync(nomeNovo)).Should().Be(1);
    }

    private async Task<(Guid IdA, Guid IdB)> CadastrarDuasCotasAsync()
    {
        using HttpClient client = _fixture.Factory.CreateClient();
        (_, _, Guid idA) = await CadastrarCotaComIdAsync(client);
        (_, _, Guid idB) = await CadastrarCotaComIdAsync(client);
        return (idA, idB);
    }

    private async Task<HttpResponseMessage[]> EnviarJuntasComBarreiraAsync(
        BarreiraDaConsultaDeNomeDeModalidade barreira, params (HttpMethod Metodo, string Rota, object Corpo)[] pedidos)
    {
        await using WebApplicationFactory<HostAssemblyMarker> servidor = ServidorComBarreira(barreira);

        // Sobe o servidor antes de armar a barreira, para que a subida não dispute com as requisições.
        using HttpClient subida = servidor.CreateClient();
        barreira.Armar();
        try
        {
            return await Task.WhenAll(pedidos.Select(p => EnviarPeloServidorAsync(servidor, p)));
        }
        finally
        {
            barreira.Desarmar();
        }
    }

    private WebApplicationFactory<HostAssemblyMarker> ServidorComBarreira(BarreiraDaConsultaDeNomeDeModalidade barreira) =>
        _fixture.Factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services =>
                services.ConfigureDbContext<MonolitoDbContext>(opcoes => opcoes.AddInterceptors(barreira))));

    private static async Task<HttpResponseMessage> EnviarPeloServidorAsync(
        WebApplicationFactory<HostAssemblyMarker> servidor, (HttpMethod Metodo, string Rota, object Corpo) pedido)
    {
        using HttpClient client = servidor.CreateClient();
        return await EnviarAsync(client, pedido.Metodo, pedido.Rota, pedido.Corpo);
    }

    private async Task<int> ContarModalidadesComNomeAsync(string nome)
    {
        using IServiceScope escopo = _fixture.Factory.Services.CreateScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        return await db.Modalidades.AsNoTracking().CountAsync(m => m.Nome == nome);
    }

    private static Dictionary<string, object> RegraMalformadaComCoerenciaRecusada((string Chave, object Valor) identificacao) => new()
    {
        [identificacao.Chave] = identificacao.Valor,
        ["nome"] = NomeUnico(),
        ["naturezaLegal"] = "AMPLA",
        ["composicaoVagas"] = "RETIRADA_DE_OUTRA_MODALIDADE",
        ["remanejamento"] = new { regra = "DESTINO_UNICO", destino = "AC" },
        ["regraDeAplicabilidade"] = new object[] { Array.Empty<object>() },
    };

    private static async Task ConferirAsync(
        HttpResponseMessage resposta, HttpStatusCode status, params (string Campo, string Codigo)[] esperadas)
    {
        resposta.StatusCode.Should().Be(status);
        using JsonDocument doc = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        (string?, string?)[] recebidas = [.. doc.RootElement.GetProperty("errors").EnumerateArray()
            .Select(static e => (e.GetProperty("field").GetString(), e.GetProperty("code").GetString()))];
        recebidas.Should().Equal(esperadas.Select(static e => ((string?)e.Campo, (string?)e.Codigo)));
        doc.RootElement.GetProperty("code").GetString().Should().Be(esperadas[0].Codigo, "o código principal é o da primeira recusa");
    }

    private static async Task<(string Codigo, string Nome)> CadastrarCotaAsync(HttpClient client)
    {
        (string codigo, string nome, _) = await CadastrarCotaComIdAsync(client);
        return (codigo, nome);
    }

    private static async Task<(string Codigo, string Nome, Guid Id)> CadastrarCotaComIdAsync(HttpClient client)
    {
        string codigo = CodigoUnico();
        string nome = NomeUnico();
        HttpResponseMessage criar = await EnviarAsync(client, HttpMethod.Post, Raiz, Cota(codigo, nome));
        criar.StatusCode.Should().Be(HttpStatusCode.Created);
        return (codigo, nome, await criar.Content.ReadFromJsonAsync<Guid>());
    }

    private static async Task<string?> LerNomeAsync(HttpClient client, Guid id)
    {
        HttpResponseMessage obter = await client.GetAsync(new Uri($"/api/configuracao/modalidades/{id}", UriKind.Relative));
        obter.StatusCode.Should().Be(HttpStatusCode.OK);
        using JsonDocument doc = JsonDocument.Parse(await obter.Content.ReadAsStringAsync());
        return doc.RootElement.GetProperty("nome").GetString();
    }

    private static object Cota(string codigo, string nome, object[]? regra = null) => new
    {
        codigo,
        nome,
        naturezaLegal = "COTA_RESERVADA",
        composicaoVagas = "DENTRO_DA_RESERVA_LEGAL",
        remanejamento = new { regra = "SEGUE_ORDEM_DE_REMANEJAMENTO" },
        regraDeAplicabilidade = regra ?? RegraDaCota,
    };

    private static object CotaParaAtualizar(Guid id, string nome, object[] regra) => new
    {
        id,
        nome,
        naturezaLegal = "COTA_RESERVADA",
        composicaoVagas = "DENTRO_DA_RESERVA_LEGAL",
        remanejamento = new { regra = "SEGUE_ORDEM_DE_REMANEJAMENTO" },
        regraDeAplicabilidade = regra,
    };

    private static object AcaoAfirmativaComDestinoInexistente(string nome) => new
    {
        codigo = CodigoUnico(),
        nome,
        naturezaLegal = "ACAO_AFIRMATIVA",
        composicaoVagas = "SUPLEMENTAR_AO_TOTAL",
        remanejamento = new { regra = "DESTINO_UNICO", destino = CodigoUnico() },
        regraDeAplicabilidade = RegraDaAcaoAfirmativa,
    };

    internal static async Task<HttpResponseMessage> EnviarAsync(HttpClient client, HttpMethod metodo, string rota, object corpo)
    {
        using HttpRequestMessage request = new(metodo, new Uri(rota, UriKind.Relative));
        request.Headers.Add("Authorization", $"{TestAuthHandler.AuthorizationScheme} {TestAuthHandler.TokenValue}");
        request.Headers.Add(TestAuthHandler.RolesHeader, "plataforma-admin");
        request.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());
        request.Content = JsonContent.Create(corpo);
        return await client.SendAsync(request);
    }

    private static string NomeUnico() => $"Modalidade de teste {Guid.NewGuid():N}";

    private static string CodigoUnico() => $"MOD_{Guid.NewGuid().ToString("N")[..10].ToUpperInvariant()}";
}
