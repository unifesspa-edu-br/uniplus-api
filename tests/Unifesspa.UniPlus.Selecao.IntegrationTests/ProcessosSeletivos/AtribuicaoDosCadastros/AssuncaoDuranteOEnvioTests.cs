namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;

using System.Net;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.DocumentosDaConvocacaoPelaBordaDeTeste;

/// <summary>
/// O envio da pessoa convocada e a assunção do cadastro dela ao mesmo tempo, os dois pela API. Um pedido é retido com a transação aberta enquanto
/// o outro roda: nenhum espera o outro, e a assunção só conta o envio já confirmado.
/// </summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class AssuncaoDuranteOEnvioTests(CascadingFixture fixture)
{
    private const string SemEnvio = "uniplus.selecao.avaliacao.sem_envio";

    [Fact]
    public async Task Assumir_EnvioAindaNaoConfirmado_RecusaSemEsperarEAceitaDepoisDaConfirmacao()
    {
        await using ConvocadaNaPreAnaliseDeTeste caso = await ConvocadaNaPreAnaliseDeTeste.CriarAsync(
            fixture, nameof(Assumir_EnvioAindaNaoConfirmado_RecusaSemEsperarEAceitaDepoisDaConfirmacao));

        await EnviarComAAssuncaoNoMeioAsync(caso);
        using HttpResponseMessage depois = await caso.AssumirAsync();

        depois.StatusCode.Should().Be(HttpStatusCode.Created, await depois.Content.ReadAsStringAsync());
        await ConferirAtribuidoAsync(caso);
    }

    [Fact]
    public async Task Reenviar_ComAAssuncaoAindaAberta_NaoEsperaEOsDoisFicamGravados()
    {
        await using ConvocadaNaPreAnaliseDeTeste caso = await ConvocadaNaPreAnaliseDeTeste.CriarAsync(
            fixture, nameof(Reenviar_ComAAssuncaoAindaAberta_NaoEsperaEOsDoisFicamGravados));
        string etag = (await EnviarAceitoAsync(caso.Candidata, caso.ConvocacaoId, await ETagAsync(caso.Candidata, caso.ConvocacaoId))).ETag;
        RetencaoDaConfirmacaoDeTeste retencao = RetencaoDaConfirmacaoDeTeste.DaAssuncao(caso.Convocado.Cadastro);
        await using WebApplicationFactory<HostAssemblyMarker> host = caso.Candidata.HostComPausa(retencao);

        await retencao.EnquantoRetidoAsync(
            caso.AssumirAsync(host), () => EnviarAceitoAsync(caso.Candidata, caso.ConvocacaoId, etag), HttpStatusCode.Created);

        await ConferirAtribuidoAsync(caso);
        (await ComprovantesAsync(caso.Candidata, caso.ConvocacaoId)).Should().HaveCount(2);
    }

    private static async Task EnviarComAAssuncaoNoMeioAsync(ConvocadaNaPreAnaliseDeTeste caso)
    {
        string etag = await ETagAsync(caso.Candidata, caso.ConvocacaoId);
        RetencaoDaConfirmacaoDeTeste retencao = RetencaoDaConfirmacaoDeTeste.DoEnvio(caso.ConvocacaoId);
        await using WebApplicationFactory<HostAssemblyMarker> host = caso.Candidata.HostComPausa(retencao);
        using HttpClient cliente = host.CreateClient();

        Task<HttpResponseMessage> envio = caso.Candidata.EnviarFormularioAsync(caso.ConvocacaoId, Habilitacao, new { }, etag, cliente: cliente);

        await retencao.EnquantoRetidoAsync(envio, () => ConferirSemEnvioAsync(caso), HttpStatusCode.OK);
    }

    private static async Task ConferirSemEnvioAsync(ConvocadaNaPreAnaliseDeTeste caso)
    {
        using HttpResponseMessage recusada = await caso.AssumirAsync();

        recusada.StatusCode.Should().Be(HttpStatusCode.Conflict, await recusada.Content.ReadAsStringAsync());
        (await AssuncaoPelaRotaDeTeste.CorpoAsync(recusada)).GetProperty("code").GetString().Should().Be(SemEnvio);
        (await caso.Avaliadora.Cenario.AtribuicoesAsync(caso.Convocado.Cadastro)).Should().BeEmpty();
    }

    private static async Task ConferirAtribuidoAsync(ConvocadaNaPreAnaliseDeTeste caso) =>
        (await caso.Avaliadora.Cenario.AtribuicoesAsync(caso.Convocado.Cadastro))
            .Should().ContainSingle().Which.DesignacaoId.Should().Be(caso.Designacao.Id);
}
