namespace Unifesspa.UniPlus.Host.IntegrationTests.Pedidos;

using System.Net;

using AwesomeAssertions;

using Unifesspa.UniPlus.Autorizacao.Domain.Entities;
using Unifesspa.UniPlus.Host.IntegrationTests.Instalacao;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Assertions;

/// <summary>
/// O perfil do pedido de concessão e o tamanho do PDF do anexo, pelo host real: ausentes ou nulos são recusados como campo
/// obrigatório, junto das demais recusas; o perfil informado que não existe segue "não encontrado"; o tamanho zero segue
/// recusado pela faixa.
/// </summary>
[Collection(MonolitoDaInstalacaoCollection.Name)]
public sealed class CamposObrigatoriosDoPedidoDeConcessaoTests : PedidosDeConcessaoTestBase
{
    public CamposObrigatoriosDoPedidoDeConcessaoTests(MonolitoDaInstalacaoFixture fixture)
        : base(fixture)
    {
    }

    [Theory(DisplayName = "Pedido sem o perfil, omitido ou nulo, é recusado como obrigatório")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Criar_PerfilAusente_RecusaObrigatorio(bool omitido)
    {
        await ResetarAsync();
        using HttpClient betina = Cliente(Betina);

        using HttpResponseMessage resposta = await EnviarAsync(betina, HttpMethod.Post, Rota, CorpoSemPerfil(omitido, Justificativa));

        await RecusaDeCampoObrigatorioNoDominio.ConferirAsync(resposta, "perfilId");
    }

    [Fact(DisplayName = "Pedido sem o perfil e com a justificativa curta devolve as duas recusas na mesma resposta")]
    public async Task Criar_PerfilAusenteEJustificativaCurta_Acumula()
    {
        await ResetarAsync();
        using HttpClient betina = Cliente(Betina);

        using HttpResponseMessage resposta = await EnviarAsync(betina, HttpMethod.Post, Rota, CorpoSemPerfil(true, "curta"));

        await RecusaDeCampoObrigatorioNoDominio.ConferirRecusasAsync(
            resposta,
            ("perfilId", RecusaDeCampoObrigatorioNoDominio.Code),
            ("justificativa", "uniplus.autorizacao.pedido.justificativa_invalida"));
    }

    [Fact(DisplayName = "Pedido com o perfil informado que não existe segue como perfil não encontrado")]
    public async Task Criar_PerfilInexistente_SegueNaoEncontrado()
    {
        await ResetarAsync();
        using HttpClient betina = Cliente(Betina);

        using HttpResponseMessage resposta = await EnviarAsync(
            betina, HttpMethod.Post, Rota, new { beneficiarioEmail = (string?)null, perfilId = Guid.NewGuid(), justificativa = Justificativa });

        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound, await resposta.Content.ReadAsStringAsync());
        (await resposta.Content.ReadAsStringAsync()).Should().Contain("uniplus.autorizacao.perfil.nao_encontrado");
    }

    [Theory(DisplayName = "Anexo sem o tamanho do PDF, omitido ou nulo, é recusado como obrigatório")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Anexar_TamanhoAusente_RecusaObrigatorio(bool omitido)
    {
        await ResetarAsync();
        using HttpClient betina = Cliente(Betina);
        Guid id = await CriarAsync(betina, PerfisDeSistema.GestorDeAcessosId, null, Leandro);
        object corpo = omitido ? new Dictionary<string, object?>() : new Dictionary<string, object?> { ["tamanhoDoPdf"] = null };

        using HttpResponseMessage resposta = await EnviarAsync(betina, HttpMethod.Post, $"{Rota}/{id}/anexos", corpo);

        await RecusaDeCampoObrigatorioNoDominio.ConferirAsync(resposta, "tamanhoDoPdf");
    }

    [Fact(DisplayName = "Anexo com o tamanho do PDF zero informado segue recusado pela faixa")]
    public async Task Anexar_TamanhoZero_RecusaPelaFaixa()
    {
        await ResetarAsync();
        using HttpClient betina = Cliente(Betina);
        Guid id = await CriarAsync(betina, PerfisDeSistema.GestorDeAcessosId, null, Leandro);

        using HttpResponseMessage resposta = await EnviarAsync(betina, HttpMethod.Post, $"{Rota}/{id}/anexos", new { tamanhoDoPdf = 0 });

        await RecusaDeCampoObrigatorioNoDominio.ConferirRecusasAsync(resposta, ("tamanhoDoPdf", "uniplus.autorizacao.pedido.anexo_invalido"));
    }

    private static Dictionary<string, object?> CorpoSemPerfil(bool omitido, string justificativa)
    {
        Dictionary<string, object?> corpo = new() { ["justificativa"] = justificativa };
        if (!omitido)
        {
            corpo["perfilId"] = null;
        }

        return corpo;
    }
}
