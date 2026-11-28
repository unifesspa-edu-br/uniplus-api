namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.ApoioDoFormularioPeloEndpoint;

/// <summary>
/// Ao redefinir as páginas do formulário, os itens que ficariam fora de seção são recusados na ordem do item, e não na ordem em
/// que o banco os devolve: o primeiro a ser nomeado é o de menor ordem, ainda que tenha sido gravado depois.
/// </summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "OutboxCapability")]
[Trait("Category", "OutboxCascading")]
public sealed class ItensForaDeSecaoNaOrdemDoItemEndpointTests(CascadingFixture fixture)
{
    [Fact(DisplayName = "Redefinir as páginas recusa os itens fora de seção na ordem do item, mesmo gravados em ordem inversa")]
    public async Task DefinirPaginas_ItensGravadosEmOrdemInversa_NomeiaPrimeiroOItemDeMenorOrdem()
    {
        Contexto contexto = await SemearRascunhoAsync(fixture, nameof(DefinirPaginas_ItensGravadosEmOrdemInversa_NomeiaPrimeiroOItemDeMenorOrdem));
        await GravarItensEmOrdemInversaAsync(contexto);

        using HttpResponseMessage resposta = await EnviarPaginasAsync(contexto, [Secao("S3", 0), Revisao(1)]);

        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        using JsonDocument corpo = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        JsonElement[] erros = [.. corpo.RootElement.GetProperty("errors").EnumerateArray()];
        erros.Select(static erro => (erro.GetProperty("field").GetString(), erro.GetProperty("code").GetString())).Should().Equal(
            ("paginas", "uniplus.estrutura_formulario.item_fora_de_secao"),
            ("paginas", "uniplus.estrutura_formulario.item_fora_de_secao"));
        erros[0].GetProperty("message").GetString().Should().Contain("BAIXA_RENDA");
        erros[1].GetProperty("message").GetString().Should().Contain("QUILOMBOLA");
    }

    private static async Task GravarItensEmOrdemInversaAsync(Contexto contexto)
    {
        using HttpResponseMessage paginas = await EnviarPaginasAsync(contexto, [Secao("S1", 0), Secao("S2", 1), Revisao(2)]);
        paginas.StatusCode.Should().Be(HttpStatusCode.NoContent, await paginas.Content.ReadAsStringAsync());
        using HttpResponseMessage itens = await contexto.PutFatosAsync(
        [
            FormularioDeInscricaoHttp.Item("QUILOMBOLA", 2, "Quilombola", "SIM_OU_NAO", "NUNCA", paginaCodigo: "S2"),
            FormularioDeInscricaoHttp.Item("BAIXA_RENDA", 1, "Baixa renda", "SIM_OU_NAO", "NUNCA", paginaCodigo: "S1"),
        ]);
        itens.StatusCode.Should().Be(HttpStatusCode.NoContent, await itens.Content.ReadAsStringAsync());
    }

    private static object Secao(string codigo, int ordem) =>
        new { codigo, ordem, tipo = "SECAO", bloco = (string?)null, apresentacao = new { titulo = $"Seção {codigo}" } };

    private static object Revisao(int ordem) =>
        new { codigo = "REVISAO", ordem, tipo = "BLOCO", bloco = "REVISAO_E_ACEITE", apresentacao = new { titulo = "Revisão e aceite" } };

    private static async Task<HttpResponseMessage> EnviarPaginasAsync(Contexto contexto, object[] paginas)
    {
        using HttpRequestMessage request = new(HttpMethod.Put, $"/api/selecao/admin/processos-seletivos/{contexto.ProcessoId}/formularios/INSCRICAO")
        {
            Content = JsonContent.Create(new { faseId = await contexto.FaseDeInscricaoAsync(), titulo = "Inscrição", obrigatorio = true, paginas }),
        };
        Autenticar(request, Autenticacao.PlataformaAdmin);
        request.Headers.TryAddWithoutValidation("Idempotency-Key", MakeIdempotencyKey());
        return await contexto.Client.SendAsync(request);
    }
}
