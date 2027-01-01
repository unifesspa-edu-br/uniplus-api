namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.DocumentosDaConvocacaoPelaBordaDeTeste;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros.PreAnalisePelaRotaDeTeste;

/// <summary>
/// O formulário que não aceita envio com o cadastro em análise: com a pré-análise em andamento nada se envia de novo, nem o documento
/// pedido, e concluída ela o envio volta a ser aceito (UNI-REQ-0625).
/// </summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class NovoEnvioDuranteAPreAnaliseTests(CascadingFixture fixture)
{
    private const string EmAnalise = "uniplus.selecao.preenchimento_da_convocacao.cadastro_em_analise";

    [Fact]
    public async Task Reenviar_ComAPreAnaliseReaberta_RecusaAteODocumentoPedido()
    {
        await using ConvocadaNaPreAnaliseDeTeste caso = await ConcluidaComPedidoAsync(
            nameof(Reenviar_ComAPreAnaliseReaberta_RecusaAteODocumentoPedido));
        // O envio que nada muda não corrige o pedido, e já basta para a pré-análise se reabrir.
        await ReenviarEReabrirAsync(caso);
        (await AceitaEnvioAsync(caso)).Should().BeFalse();

        await AnexarVerificadoAsync(caso.Candidata, caso.ConvocacaoId, ProcessoComHabilitacaoDeTeste.DocumentoDeTodos, conteudo: 'b');

        await ConferirRecusadoAsync(caso);
    }

    [Fact]
    public async Task Reenviar_ReaberturaAindaNaoConfirmada_EsperaERecusaODocumentoPedido()
    {
        await using ConvocadaNaPreAnaliseDeTeste caso = await ConcluidaComPedidoAsync(
            nameof(Reenviar_ReaberturaAindaNaoConfirmada_EsperaERecusaODocumentoPedido));
        await EnviarAsync(caso);
        await AnexarVerificadoAsync(caso.Candidata, caso.ConvocacaoId, ProcessoComHabilitacaoDeTeste.DocumentoDeTodos, conteudo: 'b');
        string etag = (await LerCadastroAsync(caso)).ETag;

        using HttpResponseMessage reenvio = await EnviarEnquantoAsync(
            caso, RetencaoDaConfirmacaoDeTeste.DaReabertura(caso.Convocado.Cadastro), retido => ReabrirAsync(caso, etag, retido));

        string recebido = await reenvio.Content.ReadAsStringAsync();
        reenvio.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, recebido);
        recebido.Should().Contain(EmAnalise);
    }

    [Fact]
    public async Task Reenviar_ConclusaoAindaNaoConfirmada_EsperaEOCadastroConcluidoAceitaOEnvio()
    {
        await using ConvocadaNaPreAnaliseDeTeste caso = await ConvocadaNaPreAnaliseDeTeste.CriarAsync(
            fixture, nameof(Reenviar_ConclusaoAindaNaoConfirmada_EsperaEOCadastroConcluidoAceitaOEnvio), permiteEnviarEmAnalise: false);
        object pedido = await PrepararAsync(caso);
        await ConferirRecusadoAsync(caso);
        (JsonElement aberto, string etag) = await LerCadastroAsync(caso);

        using HttpResponseMessage reenvio = await EnviarEnquantoAsync(
            caso, RetencaoDaConfirmacaoDeTeste.DaConclusao(caso.Convocado.Cadastro), retido => PedirAsync(
                caso, HttpMethod.Post, "/conclusoes", Conclusao(aberto, [pedido]), etag, (retido, Guid.CreateVersion7().ToString("N"))));

        reenvio.StatusCode.Should().Be(HttpStatusCode.OK, await reenvio.Content.ReadAsStringAsync());
    }

    private async Task<ConvocadaNaPreAnaliseDeTeste> ConcluidaComPedidoAsync(string nome)
    {
        ConvocadaNaPreAnaliseDeTeste caso = await ConvocadaNaPreAnaliseDeTeste.CriarAsync(
            fixture, nome, permiteEnviarEmAnalise: false);
        object pedido = await PrepararAsync(caso);
        caso.Candidata.IrPara((await ConcluirAsync(caso, pedido)).AddMinutes(1));
        return caso;
    }

    // Retém o ato da banca antes da confirmação, começa o envio e só solta o ato quando o envio espera pelo cadastro.
    private async Task<HttpResponseMessage> EnviarEnquantoAsync(ConvocadaNaPreAnaliseDeTeste caso, RetencaoDaConfirmacaoDeTeste retencao,
        Func<WebApplicationFactory<HostAssemblyMarker>, Task<HttpResponseMessage>> atoDaBanca)
    {
        await using WebApplicationFactory<HostAssemblyMarker> retido = JaNoAr(caso.Candidata.HostComPausa(retencao));
        await using WebApplicationFactory<HostAssemblyMarker> paciente = JaNoAr(EsperaPelaTravaNoHost.Derivar(caso.Candidata.Host));
        using HttpClient cliente = paciente.CreateClient();
        Task<HttpResponseMessage>? esperando = null;
        await retencao.EnquantoRetidoAsync(atoDaBanca(retido), async () =>
        {
            esperando = EnviarAsync(caso, cliente);
            await SessaoEsperandoBloqueio.AguardarAsync(fixture.ConnectionString, "FOR SHARE OF avaliacao");
        }, HttpStatusCode.Created);
        return await esperando!;
    }

    private static async Task ConferirRecusadoAsync(ConvocadaNaPreAnaliseDeTeste caso)
    {
        int comprovantes = (await ComprovantesAsync(caso.Candidata, caso.ConvocacaoId)).Count;
        int documentos = await ContarApresentacoesAsync(caso.Candidata);

        using HttpResponseMessage recusado = await caso.Candidata.EnviarFormularioAsync(
            caso.ConvocacaoId, Habilitacao, new { }, await ETagAsync(caso.Candidata, caso.ConvocacaoId));

        string recebido = await recusado.Content.ReadAsStringAsync();
        recusado.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, recebido);
        recebido.Should().Contain(EmAnalise);
        (await ComprovantesAsync(caso.Candidata, caso.ConvocacaoId)).Should().HaveCount(comprovantes);
        (await ContarApresentacoesAsync(caso.Candidata)).Should().Be(documentos);
    }

    private static async Task<bool> AceitaEnvioAsync(ConvocadaNaPreAnaliseDeTeste caso) =>
        (await AbrirAsync(caso.Candidata, caso.ConvocacaoId)).GetProperty("resumo").GetProperty("aceitaEnvio").GetBoolean();
}
