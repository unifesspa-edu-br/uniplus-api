namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ComposicaoDasBancas;

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Um pedido sobre uma banca: o método, o caminho depois do endereço da banca e o corpo.</summary>
internal sealed record PedidoSobreABanca(HttpMethod Metodo, VinculosDaBanca Banca, string Caminho, object? Corpo = null);

/// <summary>Os pedidos das ações de compor a banca, com o login de quem os envia e a permissão concedida numa unidade.</summary>
internal static class PedidosDaComposicao
{
    internal const string Consultar = "consultar";
    internal const string Incluir = "incluir";

    /// <summary>As ações de compor a banca, menos a consulta de conta, que tem provas próprias.</summary>
    internal static readonly string[] Acoes = [Consultar, Incluir, "retirar", "confirmar", "substituir", "antecipar o fim", "revogar"];

    internal static async Task<PedidoSobreABanca> DaAcaoAsync(ProcessoComUnidadeDasBancas processo, string acao) => acao switch
    {
        Consultar => ConsultaDa(processo.Heteroidentificacao),
        Incluir => InclusaoNa(processo.Heteroidentificacao),
        "retirar" => new(HttpMethod.Delete, processo.Heteroidentificacao, $"designacoes/{processo.EmMontagem.Id}"),
        "confirmar" => new(HttpMethod.Post, processo.Entrevista, "designacoes/confirmacao", new { numeroDaPortaria = "portaria 61/2026" }),
        "substituir" => new(HttpMethod.Post, processo.Heteroidentificacao, "substituicoes", Substituicao(processo)),
        "antecipar o fim" => new(HttpMethod.Post, processo.Heteroidentificacao,
            $"substituicoes/{await processo.RegistrarSubstituicaoEmCursoAsync()}/antecipacao-do-fim"),
        "revogar" => new(HttpMethod.Post, processo.Heteroidentificacao, $"designacoes/{processo.Presidencia.Id}/revogacao"),
        _ => throw new ArgumentOutOfRangeException(nameof(acao), acao, "Ação sem pedido de teste."),
    };

    internal static PedidoSobreABanca ConsultaDa(VinculosDaBanca banca) => new(HttpMethod.Get, banca, "composicao");

    internal static PedidoSobreABanca InclusaoNa(VinculosDaBanca banca, string? emissor = null, string? conta = null) =>
        new(HttpMethod.Post, banca, "designacoes", new
        {
            emissor = emissor ?? "emissor",
            contaId = conta ?? Guid.NewGuid().ToString(),
            nome = "Integrante",
            titularidade = "TITULAR",
            funcao = "INTEGRANTE",
            vigenteDe = DateTimeOffset.UtcNow,
            vigenteAte = (DateTimeOffset?)null,
        });

    /// <summary>Uma conta nova com a permissão de consultar e de designar bancas só na unidade informada.</summary>
    internal static async Task<string> NovaContaNaUnidadeAsync(IServiceProvider servicos, Guid unidadeId)
    {
        string conta = Guid.NewGuid().ToString();
        await ConcessoesDeTeste.ConcederPermissoesNaUnidadeAsync(
            servicos, conta, unidadeId, PermissaoSelecao.BancasConsultar.Codigo, PermissaoSelecao.BancasDesignar.Codigo);

        return conta;
    }

    internal static async Task<HttpStatusCode> SituacaoDaRespostaAsync(HttpClient cliente, Guid processoId, PedidoSobreABanca pedido, string conta)
    {
        using HttpResponseMessage resposta = await EnviarAsync(cliente, processoId, pedido, conta);
        if (resposta.StatusCode == HttpStatusCode.UnprocessableEntity)
        {
            Assert.Fail($"422 em {pedido.Metodo} {pedido.Caminho}: {await resposta.Content.ReadAsStringAsync()}");
        }

        return resposta.StatusCode;
    }

    internal static async Task<HttpResponseMessage> EnviarAsync(HttpClient cliente, Guid processoId, PedidoSobreABanca pedido, string conta)
    {
        using HttpRequestMessage requisicao = new(pedido.Metodo, new Uri(Endereco(processoId, pedido), UriKind.Relative));
        requisicao.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        requisicao.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, conta);
        requisicao.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.NewGuid().ToString());
        requisicao.Content = pedido.Corpo is null ? null : JsonContent.Create(pedido.Corpo);

        return await cliente.SendAsync(requisicao);
    }

    private static string Endereco(Guid processoId, PedidoSobreABanca pedido)
    {
        string etapa = pedido.Banca.EtapaId is { } id ? $"/etapas/{id}" : string.Empty;

        return $"/api/selecao/processos-seletivos/{processoId}/fases/{pedido.Banca.FaseId}{etapa}/bancas/{pedido.Banca.BancaId}/{pedido.Caminho}";
    }

    private static object Substituicao(ProcessoComUnidadeDasBancas processo) => new
    {
        designacaoSubstituidaId = processo.Presidencia.Id,
        designacaoSubstitutaId = processo.VicePresidencia.Id,
        inicio = DateTimeOffset.UtcNow.AddMinutes(-1),
        fim = DateTimeOffset.UtcNow.AddHours(1),
        motivo = "motivo reservado",
    };
}
