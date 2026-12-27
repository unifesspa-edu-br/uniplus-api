namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.DocumentosDaConvocacaoPelaBordaDeTeste;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros.PreAnalisePelaRotaDeTeste;

/// <summary>Confere a proteção dos textos da pré-análise durante o percurso pelas rotas.</summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class PreAnaliseSemVazamentoTests(CascadingFixture fixture)
{
    [Fact]
    public async Task PelasRotas_MotivoETextosDoAvaliador_SoSaemParaQuemPodeLer()
    {
        await using ConvocadaNaPreAnaliseDeTeste caso = await ConvocadaNaPreAnaliseDeTeste.CriarAsync(
            fixture, nameof(PelasRotas_MotivoETextosDoAvaliador_SoSaemParaQuemPodeLer));
        using RegistrosDoPercursoDeTeste registros = new();
        await using WebApplicationFactory<HostAssemblyMarker> host = registros.Instalar(caso.Candidata);
        using HttpClient cliente = host.CreateClient();
        string codigo = $"MOTIVO_{Guid.NewGuid():N}".ToUpperInvariant();
        string explicacao = $"Envie novamente {Guid.NewGuid():N}";
        string texto = $"Parecer de teste {Guid.NewGuid():N}";
        Guid motivo = await IncluirMotivoAsync(caso, codigo);
        object pedido = await PrepararAsync(caso, host, cliente, motivo, explicacao);
        string[] marcadores = [explicacao, texto, codigo, motivo.ToString("D"), DescricaoDoMotivo];
        await PercorrerAsync(caso, host, cliente, pedido, new { motivoId = motivo, texto }, marcadores);
        ConferirRegistros(registros, marcadores, caso.ConvocacaoId);
        await ConferirMensagensGuardadasAsync(caso, marcadores);
    }

    private static async Task<object> PrepararAsync(ConvocadaNaPreAnaliseDeTeste caso, WebApplicationFactory<HostAssemblyMarker> host,
        HttpClient cliente, Guid motivo, string explicacao)
    {
        await caso.Avaliadora.ConcederConsultaAsync();
        JsonElement formulario = await AbrirFormularioAsync(caso, cliente);
        Guid exigencia = Documento(formulario.GetProperty("documentos"), ProcessoComHabilitacaoDeTeste.DocumentoDeTodos)
            .GetProperty("exigenciaId").GetGuid();
        await EnviarAsync(caso, cliente, formulario);
        using HttpResponseMessage assumido = await caso.AssumirAsync(host);
        assumido.StatusCode.Should().Be(HttpStatusCode.Created, await assumido.Content.ReadAsStringAsync());
        return new { exigenciaId = exigencia, motivoId = motivo, explicacao };
    }

    private static async Task PercorrerAsync(ConvocadaNaPreAnaliseDeTeste caso, WebApplicationFactory<HostAssemblyMarker> host,
        HttpClient cliente, object pedido, object parecer, string[] marcadores)
    {
        await GravarRascunhoAsync(caso, host, pedido, parecer);
        await ConferirRecusaAsync(caso, host, pedido, parecer, marcadores);
        await ConcluirAsync(caso, host, [pedido], parecer);
        await ConferirLeituraAsync(caso, cliente, marcadores[0], marcadores[1], marcadores[2]);
        await ConferirLeituraDeOutraPessoaAsync(caso, cliente, marcadores);
        await EnviarAsync(caso, cliente, await AbrirFormularioAsync(caso, cliente));
        await ReabrirAsync(caso, host);
        await ConcluirAsync(caso, host, [], parecer);
    }

    private static async Task<JsonElement> AbrirFormularioAsync(ConvocadaNaPreAnaliseDeTeste caso, HttpClient cliente)
    {
        using HttpResponseMessage resposta = await caso.Candidata.AbrirAsync(caso.ConvocacaoId, Habilitacao, cliente);
        JsonElement corpo = await resposta.Content.ReadFromJsonAsync<JsonElement>();
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, corpo.ToString());
        return corpo;
    }

    private static async Task EnviarAsync(ConvocadaNaPreAnaliseDeTeste caso, HttpClient cliente, JsonElement formulario)
    {
        using HttpResponseMessage resposta = await caso.Candidata.EnviarFormularioAsync(
            caso.ConvocacaoId, Habilitacao, new { }, formulario.GetProperty("eTag").GetString(), cliente: cliente);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
    }

    private static async Task<(JsonElement Corpo, string ETag)> LerAsync(
        ConvocadaNaPreAnaliseDeTeste caso, WebApplicationFactory<HostAssemblyMarker> host)
    {
        using HttpResponseMessage resposta = await PedirAsync(caso, HttpMethod.Get, "", null, null, (host, Guid.NewGuid().ToString("N")));
        JsonElement corpo = await resposta.Content.ReadFromJsonAsync<JsonElement>();
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, corpo.ToString());
        return (corpo, resposta.Headers.ETag!.ToString());
    }

    private static async Task GravarRascunhoAsync(ConvocadaNaPreAnaliseDeTeste caso,
        WebApplicationFactory<HostAssemblyMarker> host, object pedido, object parecer)
    {
        (JsonElement aberto, string etag) = await LerAsync(caso, host);
        object conclusao = Conclusao(aberto, [pedido], parecer);
        JsonElement dados = JsonSerializer.SerializeToElement(conclusao);
        object rascunho = new
        {
            pedidos = new[] { pedido },
            parecerPreliminar = parecer,
            versaoDasMarcacoes = dados.GetProperty("versaoDasMarcacoes").GetString(),
        };
        using HttpResponseMessage resposta = await PedirAsync(caso, HttpMethod.Patch, "/rascunho-da-conferencia", rascunho, etag,
            (host, Guid.NewGuid().ToString("N")));
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
    }

    private static async Task ConferirRecusaAsync(ConvocadaNaPreAnaliseDeTeste caso, WebApplicationFactory<HostAssemblyMarker> host,
        object pedido, object parecer, string[] marcadores)
    {
        JsonElement dados = JsonSerializer.SerializeToElement(pedido);
        object invalido = new { exigenciaId = dados.GetProperty("exigenciaId").GetGuid(), motivoId = Guid.NewGuid(), explicacao = marcadores[0] };
        (JsonElement aberto, string etag) = await LerAsync(caso, host);
        using HttpResponseMessage resposta = await PedirAsync(caso, HttpMethod.Post, "/conclusoes", Conclusao(aberto, [invalido], parecer),
            etag, (host, Guid.NewGuid().ToString("N")));
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, corpo);
        corpo.Should().NotContainAny(marcadores);
    }

    private static async Task ConcluirAsync(ConvocadaNaPreAnaliseDeTeste caso, WebApplicationFactory<HostAssemblyMarker> host,
        object[] pedidos, object parecer)
    {
        (JsonElement aberto, string etag) = await LerAsync(caso, host);
        using HttpResponseMessage resposta = await PedirAsync(caso, HttpMethod.Post, "/conclusoes", Conclusao(aberto, pedidos, parecer),
            etag, (host, Guid.NewGuid().ToString("N")));
        JsonElement corpo = await resposta.Content.ReadFromJsonAsync<JsonElement>();
        resposta.StatusCode.Should().Be(HttpStatusCode.Created, corpo.ToString());
        caso.Candidata.IrPara(corpo.GetProperty("registradoEm").GetDateTimeOffset().AddMinutes(1));
    }

    private static async Task ConferirLeituraAsync(ConvocadaNaPreAnaliseDeTeste caso, HttpClient cliente,
        string explicacao, string texto, string codigo)
    {
        using HttpResponseMessage resposta = await caso.Candidata.PedidosDeReenvioAsync(caso.ConvocacaoId, cliente);
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, corpo);
        corpo.Should().Contain(explicacao).And.Contain(texto).And.Contain(codigo);
    }

    // A mesma rota, com a conta e o CPF de outra pessoa do catálogo, depois de os textos existirem.
    private static async Task ConferirLeituraDeOutraPessoaAsync(ConvocadaNaPreAnaliseDeTeste caso, HttpClient cliente, string[] marcadores)
    {
        using HttpRequestMessage pedido = new(HttpMethod.Get, new Uri(
            $"/api/selecao/processos-seletivos/{caso.Candidata.Processo.Id}/inscricao/convocacoes/{caso.ConvocacaoId}/pedidos-de-reenvio", UriKind.Relative));
        pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, "outra-pessoa-inscrita");
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.CpfHeader, PersonasDeTeste.KevinCarvalho.Valor);
        using HttpResponseMessage resposta = await cliente.SendAsync(pedido);
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound, corpo);
        corpo.Should().NotContainAny(marcadores);
    }

    private static async Task ReabrirAsync(ConvocadaNaPreAnaliseDeTeste caso, WebApplicationFactory<HostAssemblyMarker> host)
    {
        (JsonElement _, string etag) = await LerAsync(caso, host);
        using HttpResponseMessage resposta = await PedirAsync(caso, HttpMethod.Post, "/reaberturas", new { }, etag,
            (host, Guid.NewGuid().ToString("N")));
        resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
    }

    // Cada captura precisa ter visto este percurso: sem isso, a ausência dos textos não provaria nada.
    private static void ConferirRegistros(RegistrosDoPercursoDeTeste registros, string[] marcadores, Guid convocacao)
    {
        foreach (string marcador in marcadores)
        {
            registros.LugaresCom(marcador).Should().BeEmpty($"o marcador {marcador} deve ficar protegido");
        }

        registros.LugaresCom("conclusoes").Should().Contain(["log", "rastro", "métrica"]);
        registros.LugaresCom(convocacao.ToString("D")).Should().Contain("mensagem da fila");
    }

    private static async Task ConferirMensagensGuardadasAsync(ConvocadaNaPreAnaliseDeTeste caso, string[] marcadores)
    {
        foreach (string marcador in marcadores)
        {
            int encontradas = await caso.Candidata.ConsultarAsync(banco => banco.Database.SqlQuery<int>($"""
                SELECT count(*)::int AS "Value" FROM (
                    SELECT body, '' AS erro FROM wolverine.wolverine_outgoing_envelopes
                    UNION ALL SELECT body, '' FROM wolverine.wolverine_incoming_envelopes
                    UNION ALL SELECT body, coalesce(exception_message, '') FROM wolverine.wolverine_dead_letters) mensagens
                WHERE position(convert_to({marcador}, 'UTF8') in body) > 0 OR position({marcador} in erro) > 0
                """).SingleAsync());
            encontradas.Should().Be(0, $"nenhuma mensagem guardada pode trazer {marcador}");
        }
    }
}
