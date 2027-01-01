namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;

using System.Net;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.DocumentosDaConvocacaoPelaBordaDeTeste;

/// <summary>
/// O envio da pessoa convocada e a assunção do cadastro dela ao mesmo tempo, os dois pela API. Um pedido é retido com a transação aberta e o
/// outro espera o bloqueio do cadastro: depois da confirmação do primeiro, os dois terminam, e a assunção enxerga o envio.
/// </summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class AssuncaoDuranteOEnvioTests(CascadingFixture fixture)
{
    private const string BloqueioDeQuemAssume = "FOR NO KEY UPDATE OF avaliacao";
    private const string BloqueioDeQuemEnvia = "FOR SHARE OF avaliacao";
    private const string ForaDoPrazo = "uniplus.selecao.formulario_processo.envio_fora_do_prazo";
    private const string EmAnalise = "uniplus.selecao.preenchimento_da_convocacao.cadastro_em_analise";

    [Fact]
    public async Task Assumir_EnvioAindaNaoConfirmado_EsperaAConfirmacaoEAssume()
    {
        await using ConvocadaNaPreAnaliseDeTeste caso = await CriarAsync(nameof(Assumir_EnvioAindaNaoConfirmado_EsperaAConfirmacaoEAssume));
        string etag = await ETagAsync(caso.Candidata, caso.ConvocacaoId);
        RetencaoDaConfirmacaoDeTeste retencao = RetencaoDaConfirmacaoDeTeste.DoEnvio(caso.ConvocacaoId);
        await using WebApplicationFactory<HostAssemblyMarker> host = caso.Candidata.HostComPausa(retencao);
        await using WebApplicationFactory<HostAssemblyMarker> paciente = PacienteJaNoAr(caso);
        using HttpClient cliente = host.CreateClient();

        using HttpResponseMessage assumida = await EnquantoOutroEsperaAsync(retencao,
            (EnviarAsync(caso, cliente, etag), HttpStatusCode.OK), BloqueioDeQuemAssume, () => caso.AssumirAsync(paciente));

        assumida.StatusCode.Should().Be(HttpStatusCode.Created, await assumida.Content.ReadAsStringAsync());
        await ConferirGravadosAsync(caso, envios: 1);
    }

    [Fact]
    public async Task Reenviar_ComAAssuncaoAindaAberta_EsperaAConfirmacaoEOsDoisFicamGravados()
    {
        await using ConvocadaNaPreAnaliseDeTeste caso = await CriarAsync(nameof(Reenviar_ComAAssuncaoAindaAberta_EsperaAConfirmacaoEOsDoisFicamGravados));
        string etag = await EnviarOPrimeiroAsync(caso);
        RetencaoDaConfirmacaoDeTeste retencao = RetencaoDaConfirmacaoDeTeste.DaAssuncao(caso.Convocado.Cadastro);
        await using WebApplicationFactory<HostAssemblyMarker> host = caso.Candidata.HostComPausa(retencao);
        await using WebApplicationFactory<HostAssemblyMarker> paciente = PacienteJaNoAr(caso);
        using HttpClient cliente = paciente.CreateClient();

        using HttpResponseMessage reenvio = await EnquantoOutroEsperaAsync(retencao,
            (caso.AssumirAsync(host), HttpStatusCode.Created), BloqueioDeQuemEnvia, () => EnviarAsync(caso, cliente, etag));

        reenvio.StatusCode.Should().Be(HttpStatusCode.OK, await reenvio.Content.ReadAsStringAsync());
        await ConferirGravadosAsync(caso, envios: 2);
    }

    [Fact]
    public async Task Reenviar_SemPermitirEnvioEmAnalise_ComAAssuncaoAindaAberta_EsperaERecusa()
    {
        await using ConvocadaNaPreAnaliseDeTeste caso = await CriarAsync(
            nameof(Reenviar_SemPermitirEnvioEmAnalise_ComAAssuncaoAindaAberta_EsperaERecusa), permiteEnviarEmAnalise: false);
        string etag = await EnviarOPrimeiroAsync(caso);
        RetencaoDaConfirmacaoDeTeste retencao = RetencaoDaConfirmacaoDeTeste.DaAssuncao(caso.Convocado.Cadastro);
        await using WebApplicationFactory<HostAssemblyMarker> host = caso.Candidata.HostComPausa(retencao);
        await using WebApplicationFactory<HostAssemblyMarker> paciente = PacienteJaNoAr(caso);
        using HttpClient cliente = paciente.CreateClient();

        using HttpResponseMessage reenvio = await EnquantoOutroEsperaAsync(retencao,
            (caso.AssumirAsync(host), HttpStatusCode.Created), BloqueioDeQuemEnvia, () => EnviarAsync(caso, cliente, etag));

        await ConferirRecusadoPelaAnaliseAsync(reenvio);
        await ConferirGravadosAsync(caso, envios: 1);
    }

    [Fact]
    public async Task Assumir_SemPermitirEnvioEmAnalise_ComOReenvioNaoConfirmado_AssumeDepoisEOReenvioVale()
    {
        await using ConvocadaNaPreAnaliseDeTeste caso = await CriarAsync(
            nameof(Assumir_SemPermitirEnvioEmAnalise_ComOReenvioNaoConfirmado_AssumeDepoisEOReenvioVale), permiteEnviarEmAnalise: false);
        string etag = await EnviarOPrimeiroAsync(caso);
        RetencaoDaConfirmacaoDeTeste retencao = RetencaoDaConfirmacaoDeTeste.DoReenvio(caso.ConvocacaoId);
        await using WebApplicationFactory<HostAssemblyMarker> host = caso.Candidata.HostComPausa(retencao);
        await using WebApplicationFactory<HostAssemblyMarker> paciente = PacienteJaNoAr(caso);
        using HttpClient cliente = host.CreateClient();

        using HttpResponseMessage assumida = await EnquantoOutroEsperaAsync(retencao,
            (EnviarAsync(caso, cliente, etag), HttpStatusCode.OK), BloqueioDeQuemAssume, () => caso.AssumirAsync(paciente));

        assumida.StatusCode.Should().Be(HttpStatusCode.Created, await assumida.Content.ReadAsStringAsync());
        await ConferirGravadosAsync(caso, envios: 2);
    }

    [Fact]
    public async Task Reenviar_SemPermitirEnvioEmAnalise_ComOPrazoVencidoNaEspera_RecusaOPrazoEAAnalise()
    {
        await using ConvocadaNaPreAnaliseDeTeste caso = await CriarAsync(
            nameof(Reenviar_SemPermitirEnvioEmAnalise_ComOPrazoVencidoNaEspera_RecusaOPrazoEAAnalise), permiteEnviarEmAnalise: false);
        string etag = await EnviarOPrimeiroAsync(caso);
        RetencaoDaConfirmacaoDeTeste retencao = RetencaoDaConfirmacaoDeTeste.DaAssuncao(caso.Convocado.Cadastro);
        await using WebApplicationFactory<HostAssemblyMarker> host = caso.Candidata.HostComPausa(retencao);
        await using WebApplicationFactory<HostAssemblyMarker> paciente = PacienteJaNoAr(caso);
        using HttpClient cliente = paciente.CreateClient();

        await ConferirRecusasAsync(EnviarComOPrazoVencidoAsync(caso, host, retencao, cliente, etag),
            HttpStatusCode.UnprocessableEntity, (null, ForaDoPrazo), (null, EmAnalise));
    }

    [Fact]
    public async Task Reenviar_ComOLimiteDaEsperaEstourado_Responde503ESoAChaveNovaEnvia()
    {
        await using ConvocadaNaPreAnaliseDeTeste caso = await CriarAsync(nameof(Reenviar_ComOLimiteDaEsperaEstourado_Responde503ESoAChaveNovaEnvia));
        string etag = await EnviarOPrimeiroAsync(caso);
        RetencaoDaConfirmacaoDeTeste retencao = RetencaoDaConfirmacaoDeTeste.DaAssuncao(caso.Convocado.Cadastro);
        await using WebApplicationFactory<HostAssemblyMarker> host = caso.Candidata.HostComPausa(retencao);
        await using WebApplicationFactory<HostAssemblyMarker> apressado = ComEsperaCurta(caso);
        using HttpClient cliente = apressado.CreateClient();
        string chave = Guid.CreateVersion7().ToString("N");

        await retencao.EnquantoRetidoAsync(
            caso.AssumirAsync(host), () => ConferirEsperaEsgotadaAsync(caso, cliente, etag, chave), HttpStatusCode.Created);

        await ConferirRepeticaoEReenvioAsync(caso, cliente, etag, chave);
    }

    private static async Task ConferirEsperaEsgotadaAsync(ConvocadaNaPreAnaliseDeTeste caso, HttpClient cliente, string etag, string chave)
    {
        int documentos = await ContarApresentacoesAsync(caso.Candidata);

        using HttpResponseMessage recusado = await EnviarAsync(caso, cliente, etag, chave);

        await CenarioDeEsperaPelaTrava.ConferirEsperaEsgotadaGuardadaAsync(recusado);
        (await ComprovantesAsync(caso.Candidata, caso.ConvocacaoId)).Should().ContainSingle();
        (await ContarApresentacoesAsync(caso.Candidata)).Should().Be(documentos);
    }

    // Com a linha solta, a mesma chave devolve a recusa guardada; a chave nova, com o mesmo ETag, envia.
    private static async Task ConferirRepeticaoEReenvioAsync(
        ConvocadaNaPreAnaliseDeTeste caso, HttpClient cliente, string etag, string chave)
    {
        using HttpResponseMessage repetido = await EnviarAsync(caso, cliente, etag, chave);
        await CenarioDeEsperaPelaTrava.ConferirEsperaEsgotadaGuardadaAsync(repetido);

        using HttpResponseMessage enviado = await EnviarAsync(caso, cliente, etag);

        enviado.StatusCode.Should().Be(HttpStatusCode.OK, await enviado.Content.ReadAsStringAsync());
        await ConferirGravadosAsync(caso, envios: 2);
    }

    // Com o envio parado no bloqueio do cadastro, o relógio passa do fim do prazo antes de a assunção confirmar.
    private async Task<HttpResponseMessage> EnviarComOPrazoVencidoAsync(ConvocadaNaPreAnaliseDeTeste caso,
        WebApplicationFactory<HostAssemblyMarker> host, RetencaoDaConfirmacaoDeTeste retencao, HttpClient cliente, string etag)
    {
        Task<HttpResponseMessage>? esperando = null;
        await retencao.EnquantoRetidoAsync(caso.AssumirAsync(host), async () =>
        {
            esperando = EnviarAsync(caso, cliente, etag);
            await SessaoEsperandoBloqueio.AguardarAsync(fixture.ConnectionString, BloqueioDeQuemEnvia);
            caso.Candidata.IrPara(ProcessoComHabilitacaoDeTeste.FimDoEnvio.AddMinutes(1));
        }, HttpStatusCode.Created);
        return await esperando!;
    }

    // Retém o primeiro pedido, começa o segundo, espera que ele pare no bloqueio do cadastro e só então solta o primeiro.
    private async Task<HttpResponseMessage> EnquantoOutroEsperaAsync(RetencaoDaConfirmacaoDeTeste retencao,
        (Task<HttpResponseMessage> Pedido, HttpStatusCode Esperado) retido, string bloqueio, Func<Task<HttpResponseMessage>> outro)
    {
        Task<HttpResponseMessage>? esperando = null;
        await retencao.EnquantoRetidoAsync(retido.Pedido, async () =>
        {
            esperando = outro();
            await SessaoEsperandoBloqueio.AguardarAsync(fixture.ConnectionString, bloqueio);
            esperando.IsCompleted.Should().BeFalse();
        }, retido.Esperado);
        return await esperando!;
    }

    private Task<ConvocadaNaPreAnaliseDeTeste> CriarAsync(string nome, bool? permiteEnviarEmAnalise = null) =>
        ConvocadaNaPreAnaliseDeTeste.CriarAsync(fixture, nome, permiteEnviarEmAnalise);

    private static async Task<string> EnviarOPrimeiroAsync(ConvocadaNaPreAnaliseDeTeste caso) =>
        (await EnviarAceitoAsync(caso.Candidata, caso.ConvocacaoId, await ETagAsync(caso.Candidata, caso.ConvocacaoId))).ETag;

    private static Task<HttpResponseMessage> EnviarAsync(
        ConvocadaNaPreAnaliseDeTeste caso, HttpClient cliente, string etag, string? chave = null) =>
        caso.Candidata.EnviarFormularioAsync(caso.ConvocacaoId, Habilitacao, new { }, etag, chave, cliente);

    // Sobe antes de qualquer pedido retido: a subida aplica os scripts do banco e esperaria a transação aberta.
    private static WebApplicationFactory<HostAssemblyMarker> PacienteJaNoAr(ConvocadaNaPreAnaliseDeTeste caso)
    {
        WebApplicationFactory<HostAssemblyMarker> paciente = EsperaPelaTravaNoHost.Derivar(caso.Candidata.Host);
        _ = paciente.Services;
        return paciente;
    }

    private static WebApplicationFactory<HostAssemblyMarker> ComEsperaCurta(ConvocadaNaPreAnaliseDeTeste caso) =>
        caso.Candidata.Host.WithWebHostBuilder(static construtor =>
            EsperaPelaTravaNoHost.DefinirAEspera(construtor, CenarioDeEsperaPelaTrava.LimiteDaEspera));

    private static async Task ConferirRecusadoPelaAnaliseAsync(HttpResponseMessage reenvio)
    {
        string corpo = await reenvio.Content.ReadAsStringAsync();
        reenvio.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, corpo);
        corpo.Should().Contain(EmAnalise);
    }

    private static async Task ConferirGravadosAsync(ConvocadaNaPreAnaliseDeTeste caso, int envios)
    {
        await ConferirAtribuidoAsync(caso);
        (await ComprovantesAsync(caso.Candidata, caso.ConvocacaoId)).Should().HaveCount(envios);
    }

    private static async Task ConferirAtribuidoAsync(ConvocadaNaPreAnaliseDeTeste caso) =>
        (await caso.Avaliadora.Cenario.AtribuicoesAsync(caso.Convocado.Cadastro))
            .Should().ContainSingle().Which.DesignacaoId.Should().Be(caso.Designacao.Id);
}
