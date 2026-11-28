namespace Unifesspa.UniPlus.Host.IntegrationTests.Pedidos;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Autorizacao.Domain.Entities;
using Unifesspa.UniPlus.Host.IntegrationTests.Instalacao;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Assertions;

/// <summary>
/// A criação do pedido de concessão pelo host real, quanto ao pedido ativo igual e às recusas somadas: o duplicado só vale para
/// a mesma pessoa, o mesmo perfil e o mesmo escopo, e sai na mesma resposta das recusas de campo, por último. Perfil e unidade
/// inexistentes também saem juntos das demais recusas, na ordem em que o domínio as confere.
/// </summary>
[Collection(MonolitoDaInstalacaoCollection.Name)]
public sealed class PedidosDeConcessaoDuplicadoERecusasJuntasTests : PedidosDeConcessaoTestBase
{
    private const string CodigoDoDuplicado = "uniplus.autorizacao.pedido.pedido_duplicado";
    private const string CodigoDaJustificativa = "uniplus.autorizacao.pedido.justificativa_invalida";

    public PedidosDeConcessaoDuplicadoERecusasJuntasTests(MonolitoDaInstalacaoFixture fixture)
        : base(fixture)
    {
    }

    [Fact(DisplayName = "Outro beneficiário, no mesmo perfil e na mesma unidade, não é duplicado")]
    public async Task OutroBeneficiario_NaoEDuplicado()
    {
        (Guid perfil, Guid unidade) = await PerfilEUnidadeAsync(sensivel: false);
        using HttpClient betina = Cliente(Betina);
        await CriarAsync(betina, perfil, unidade, Leandro);

        using HttpResponseMessage resposta = await CriarBrutoAsync(betina, perfil, unidade, Diogo.Email);

        resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
    }

    [Fact(DisplayName = "No escopo da instituição, o pedido ativo igual é duplicado")]
    public async Task EscopoDaInstituicao_PedidoAtivoIgual_EDuplicado()
    {
        await ResetarAsync();
        using HttpClient betina = Cliente(Betina);
        await CriarAsync(betina, PerfisDeSistema.GestorDeAcessosId, null, Leandro);

        using HttpResponseMessage repetido = await CriarBrutoAsync(betina, PerfisDeSistema.GestorDeAcessosId, null, Leandro.Email);

        await ConferirRecusaAsync(repetido, HttpStatusCode.Conflict, "pedido_duplicado");
    }

    [Fact(DisplayName = "O pedido duplicado com a justificativa curta devolve as duas recusas, a do campo e depois o duplicado")]
    public async Task Duplicado_ComJustificativaCurta_SomaAsRecusas()
    {
        (Guid perfil, Guid unidade) = await PerfilEUnidadeAsync(sensivel: false);
        using HttpClient betina = Cliente(Betina);
        await CriarAsync(betina, perfil, unidade, Leandro);

        using HttpResponseMessage resposta = await CriarBrutoAsync(betina, perfil, unidade, Leandro.Email, "curta");

        await ConferirRecusasAsync(resposta, HttpStatusCode.UnprocessableEntity, ("justificativa", CodigoDaJustificativa), (null, CodigoDoDuplicado));
    }

    [Fact(DisplayName = "Perfil inexistente com a justificativa curta é não encontrado e lista o perfil e a justificativa, nessa ordem")]
    public async Task PerfilInexistente_ComJustificativaCurta_ListaAsDuasRecusas()
    {
        await ResetarAsync();
        using HttpClient betina = Cliente(Betina);

        using HttpResponseMessage resposta = await CriarBrutoAsync(betina, Guid.NewGuid(), null, Leandro.Email, "curta");

        await ConferirRecusasAsync(
            resposta, HttpStatusCode.NotFound, ("perfilId", "uniplus.autorizacao.perfil.nao_encontrado"), ("justificativa", CodigoDaJustificativa));
    }

    [Fact(DisplayName = "Sem o perfil e com a unidade inexistente, lista o perfil obrigatório e a unidade")]
    public async Task SemPerfil_UnidadeInexistente_ListaPerfilEUnidade()
    {
        await ResetarAsync();
        using HttpClient betina = Cliente(Betina);

        using HttpResponseMessage resposta = await EnviarAsync(
            betina, HttpMethod.Post, Rota, new { beneficiarioEmail = Leandro.Email, unidadeId = Guid.NewGuid(), justificativa = Justificativa });

        await ConferirRecusasAsync(
            resposta,
            HttpStatusCode.UnprocessableEntity,
            ("perfilId", RecusaDeCampoObrigatorioNoDominio.Code),
            ("unidadeId", "uniplus.autorizacao.pedido.unidade_inexistente"));
    }

    private static async Task ConferirRecusasAsync(
        HttpResponseMessage resposta, HttpStatusCode status, params (string? Campo, string Codigo)[] esperadas)
    {
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(status, corpo);
        using JsonDocument problema = JsonDocument.Parse(corpo);
        problema.RootElement.GetProperty("errors").EnumerateArray()
            .Select(static e => (CampoDe(e), e.GetProperty("code").GetString()!))
            .Should().Equal(esperadas);
    }

    private static string? CampoDe(JsonElement erro) =>
        erro.TryGetProperty("field", out JsonElement campo) && campo.ValueKind == JsonValueKind.String ? campo.GetString() : null;
}
