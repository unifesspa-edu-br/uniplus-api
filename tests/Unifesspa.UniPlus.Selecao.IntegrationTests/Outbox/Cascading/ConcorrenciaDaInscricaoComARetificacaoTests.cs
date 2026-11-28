namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.RetificacaoDeProcessoPublicadoDeTeste;

/// <summary>
/// O envio da inscrição e a retificação do mesmo processo, pelas operações reais, nos dois sentidos: quem chega depois espera a
/// confirmação de quem chegou antes e decide sobre o que ela gravou. O prazo de inscrição é a razão de a ordem importar.
/// </summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "OutboxCapability")]
public sealed class ConcorrenciaDaInscricaoComARetificacaoTests
{
    private const int DiasDeProrrogacao = 10;

    private static readonly TimeSpan EsperaDaSondagem = TimeSpan.FromSeconds(10);

    private readonly CascadingFixture _fixture;

    public ConcorrenciaDaInscricaoComARetificacaoTests(CascadingFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact(DisplayName = "A inscrição que chega com o prazo vencido enquanto a retificação prorroga espera a confirmação e é aceita sobre o prazo prorrogado")]
    public async Task InscricaoDuranteARetificacao_EsperaEEDecididaSobreOPrazoProrrogado()
    {
        await using CenarioDaRetificacaoAtomica cenario = await PublicadoComPrazoDeUmDiaAsync(nameof(InscricaoDuranteARetificacao_EsperaEEDecididaSobreOPrazoProrrogado));
        JsonElement rascunho = await InscricaoPelaBordaDeTeste.IniciarAsync(cenario.Cliente, cenario.ProcessoId);
        (Task<Result> retificacao, int pidDaRetificacao) = await RetificarRetendoAConfirmacaoAsync(cenario);
        cenario.Relogio!.Advance(TimeSpan.FromDays(2));
        Task<HttpResponseMessage> envio = InscricaoPelaBordaDeTeste.EnviarORascunhoAsync(cenario.Cliente, cenario.ProcessoId, rascunho);
        await EstadoDaRetificacaoNoBanco.AguardarInscricaoEsperandoPelaRetificacaoAsync(cenario.Servicos, pidDaRetificacao, EsperaDaSondagem);
        envio.IsCompleted.Should().BeFalse("a inscrição espera a confirmação da retificação, que tem a trava do processo");
        cenario.Controle.Liberar();

        (await retificacao).IsSuccess.Should().BeTrue();
        await ConferirEnvioDecididoSobreAVersaoNovaAsync(cenario, envio);
    }

    // Depois da espera o envio decide sobre o que a retificação confirmou: o ETag que a candidata leu é da versão anterior e é
    // recusado, e o mesmo envio, com a inscrição lida de novo, é aceito sobre o prazo prorrogado, embora o prazo antigo já tenha vencido.
    private static async Task ConferirEnvioDecididoSobreAVersaoNovaAsync(CenarioDaRetificacaoAtomica cenario, Task<HttpResponseMessage> envio)
    {
        using HttpResponseMessage recusado = await envio;
        recusado.StatusCode.Should().Be(HttpStatusCode.PreconditionFailed, await recusado.Content.ReadAsStringAsync());
        JsonElement relida = await InscricaoPelaBordaDeTeste.LerAsync(cenario.Cliente, cenario.ProcessoId);

        using HttpResponseMessage aceito = await InscricaoPelaBordaDeTeste.EnviarORascunhoAsync(cenario.Cliente, cenario.ProcessoId, relida);

        aceito.StatusCode.Should().Be(HttpStatusCode.OK, await aceito.Content.ReadAsStringAsync());
    }

    [Fact(DisplayName = "Sem a prorrogação, a mesma inscrição enviada com o prazo vencido é recusada")]
    public async Task InscricaoComOPrazoVencidoSemRetificacao_ERecusada()
    {
        await using CenarioDaRetificacaoAtomica cenario = await PublicadoComPrazoDeUmDiaAsync(nameof(InscricaoComOPrazoVencidoSemRetificacao_ERecusada));
        JsonElement rascunho = await InscricaoPelaBordaDeTeste.IniciarAsync(cenario.Cliente, cenario.ProcessoId);
        cenario.Relogio!.Advance(TimeSpan.FromDays(2));

        using HttpResponseMessage resposta = await InscricaoPelaBordaDeTeste.EnviarORascunhoAsync(cenario.Cliente, cenario.ProcessoId, rascunho);

        ((int)resposta.StatusCode).Should().BeInRange(400, 499, await resposta.Content.ReadAsStringAsync());
    }

    [Fact(DisplayName = "A retificação que chega com o envio da inscrição em confirmação espera por ele e grava a versão nova depois")]
    public async Task RetificacaoDuranteOEnvioDaInscricao_EsperaEGravaDepois()
    {
        await using CenarioDaRetificacaoAtomica cenario = await PublicadoComPrazoDeUmDiaAsync(nameof(RetificacaoDuranteOEnvioDaInscricao_EsperaEGravaDepois));
        JsonElement rascunho = await InscricaoPelaBordaDeTeste.IniciarAsync(cenario.Cliente, cenario.ProcessoId);
        Guid documento = await cenario.SemearDocumentoAsync();
        cenario.RetencaoDaInscricao.Armar(cenario.ProcessoId);
        Task<HttpResponseMessage> envio = InscricaoPelaBordaDeTeste.EnviarORascunhoAsync(cenario.Cliente, cenario.ProcessoId, rascunho);
        int pidDaInscricao = await EsperarARetencaoDoEnvioAsync(cenario, envio);
        Task<Result> retificacao = cenario.RetificarAsync(documento, alterarODocumento: ProrrogarAPrimeiraFase);
        await ConferirQueARetificacaoEsperaAsync(cenario, retificacao, documento, pidDaInscricao);
        cenario.RetencaoDaInscricao.Liberar();

        using HttpResponseMessage resposta = await envio;
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
        (await retificacao).IsSuccess.Should().BeTrue();
        (await VersoesAsync(_fixture, cenario.ProcessoId)).Should().Be(2);
    }

    private static async Task<int> EsperarARetencaoDoEnvioAsync(CenarioDaRetificacaoAtomica cenario, Task<HttpResponseMessage> envio)
    {
        Task<int> retida = cenario.RetencaoDaInscricao.AguardarRetidaAsync();
        await Task.WhenAny(retida, envio);
        if (envio.IsCompleted)
        {
            using HttpResponseMessage resposta = await envio;
            envio.IsCompleted.Should().BeFalse($"o envio devia parar na confirmação, e terminou com {(int)resposta.StatusCode} {await resposta.Content.ReadAsStringAsync()}");
        }

        return await retida;
    }

    private async Task ConferirQueARetificacaoEsperaAsync(CenarioDaRetificacaoAtomica cenario, Task<Result> retificacao, Guid documento, int pidDaInscricao)
    {
        await EstadoDaRetificacaoNoBanco.AguardarSessaoEsperandoPelaTravaDeAsync(
            cenario.Servicos, pidDaInscricao, () => cenario.Conexoes.ProcessosDoBancoDe(documento), EsperaDaSondagem);

        retificacao.IsCompleted.Should().BeFalse("a retificação espera a inscrição, que tem a trava do processo para leitura");
        (await VersoesAsync(_fixture, cenario.ProcessoId)).Should().Be(1, "a versão nova só é gravada depois de a inscrição confirmar");
    }

    private static async Task ExigirQueNaoTerminouAsync(Task<Result> retificacao)
    {
        if (retificacao.IsCompleted)
        {
            Result resultado = await retificacao;
            string causas = string.Join(';', resultado.Errors.Select(static e => $"{e.Field}:{e.Error.Code}"));
            retificacao.IsCompleted.Should().BeFalse($"a retificação devia parar na confirmação, e terminou com {resultado.Error?.Code} {causas}");
        }
    }

    /// <summary>Começa a retificação que prorroga o prazo e a deixa com a confirmação retida; devolve o processo do banco que a atende.</summary>
    private static async Task<(Task<Result> Retificacao, int PidDaConexao)> RetificarRetendoAConfirmacaoAsync(CenarioDaRetificacaoAtomica cenario)
    {
        Guid documento = await cenario.SemearDocumentoAsync();
        cenario.Controle.Armar(cenario.ProcessoId, ComportamentoNaConfirmacao.Reter);
        Task<Result> retificacao = cenario.RetificarAsync(documento, alterarODocumento: ProrrogarAPrimeiraFase);
        Task<ConteudoDaTransacaoDaRetificacao> observada = cenario.Controle.AguardarObservadoAsync();
        await Task.WhenAny(observada, retificacao);
        await ExigirQueNaoTerminouAsync(retificacao);

        return (retificacao, (await observada).PidDaConexao);
    }

    private Task<CenarioDaRetificacaoAtomica> PublicadoComPrazoDeUmDiaAsync(string nome) =>
        CenarioDaRetificacaoAtomica.PublicadoComInscricaoAsync(_fixture, nome, DateTimeOffset.UtcNow.AddDays(1));

    private static void ProrrogarAPrimeiraFase(JsonObject configuracao) =>
        MudarOFimDaPrimeiraFase(configuracao, DiasDeProrrogacao);
}
