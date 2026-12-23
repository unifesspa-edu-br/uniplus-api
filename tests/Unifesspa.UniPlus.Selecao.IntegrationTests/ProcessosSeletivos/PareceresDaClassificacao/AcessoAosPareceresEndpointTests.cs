namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.PareceresDaClassificacao;

using System.Net;

using AwesomeAssertions;

using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

/// <summary>O corpo enviado não é um JSON válido: a resposta de acesso só sai se ele nem chegou a ser lido.</summary>
[Collection(CascadingCollection.Name)]
public sealed class AcessoAosPareceresEndpointTests(CascadingFixture fixture)
{
    private const string CorpoIlegivel = "{";

    [Fact(DisplayName = "Sem identidade, a resposta é 401")]
    public async Task Emitir_SemIdentidade_NaoAutenticado()
    {
        await using BancaDoParecerPeloEndpoint banca = await BancaDoParecerPeloEndpoint.CriarAsync(fixture);

        await ExigirAsync(banca, null, HttpStatusCode.Unauthorized);
    }

    [Fact(DisplayName = "Quem tem a permissão e não foi designado na banca não a encontra")]
    public async Task Emitir_SemDesignacao_NaoEncontrado()
    {
        await using BancaDoParecerPeloEndpoint banca = await BancaDoParecerPeloEndpoint.CriarAsync(fixture);

        await ExigirAsync(banca, await banca.ComPermissaoAsync(), HttpStatusCode.NotFound);
    }

    [Fact(DisplayName = "Quem foi designado e tem a permissão só em outra unidade não encontra a banca")]
    public async Task Emitir_PermissaoEmOutraUnidade_NaoEncontrado()
    {
        await using BancaDoParecerPeloEndpoint banca = await BancaDoParecerPeloEndpoint.CriarAsync(fixture);
        string conta = await banca.ComPermissaoAsync(Guid.NewGuid());
        await banca.DesignarAsync(conta);

        await ExigirAsync(banca, conta, HttpStatusCode.NotFound);
    }

    [Fact(DisplayName = "Quem foi designado e não tem a permissão não encontra a banca")]
    public async Task Emitir_SemPermissao_NaoEncontrado()
    {
        await using BancaDoParecerPeloEndpoint banca = await BancaDoParecerPeloEndpoint.CriarAsync(fixture);
        string conta = Guid.NewGuid().ToString();
        await banca.DesignarAsync(conta);

        await ExigirAsync(banca, conta, HttpStatusCode.NotFound);
    }

    [Fact(DisplayName = "A banca pedida em outra fase, ou que não existe, não é encontrada")]
    public async Task Emitir_BancaOuFaseErrada_NaoEncontrado()
    {
        await using BancaDoParecerPeloEndpoint banca = await BancaDoParecerPeloEndpoint.CriarAsync(fixture);
        string conta = await banca.IntegranteAsync();

        await ExigirAsync(banca, conta, HttpStatusCode.NotFound, faseId: Guid.NewGuid());
        await ExigirAsync(banca, conta, HttpStatusCode.NotFound, bancaId: Guid.NewGuid());
    }

    [Fact(DisplayName = "O integrante da banca que tem inscrição no processo está impedido")]
    public async Task Emitir_IntegranteInscritoNoProcesso_Impedido()
    {
        await using BancaDoParecerPeloEndpoint banca = await BancaDoParecerPeloEndpoint.CriarAsync(fixture);
        string conta = await banca.IntegranteAsync();
        InscricaoRecord inscricao = ApoioDaUnidadeDaFaseNaVersaoVigente.InscricaoSubmetida(banca.Cenario.ProcessoId, CenarioDeDesignacaoParaAutorizacao.Inicio);
        (inscricao.ContaId, inscricao.EmissorToken) = (conta, TestAuthHandler.DefaultIssuer);
        banca.Cenario.Contexto.Inscricoes.Add(inscricao);
        await banca.Cenario.Contexto.SaveChangesAsync();

        await ExigirAsync(banca, conta, HttpStatusCode.Forbidden);
    }

    private static async Task ExigirAsync(BancaDoParecerPeloEndpoint banca, string? conta, HttpStatusCode esperado, Guid? faseId = null, Guid? bancaId = null)
    {
        using HttpResponseMessage resposta = await banca.EnviarAsync(conta, CorpoIlegivel, Guid.NewGuid().ToString(), faseId, bancaId);
        resposta.StatusCode.Should().Be(esperado, await resposta.Content.ReadAsStringAsync());
    }
}
