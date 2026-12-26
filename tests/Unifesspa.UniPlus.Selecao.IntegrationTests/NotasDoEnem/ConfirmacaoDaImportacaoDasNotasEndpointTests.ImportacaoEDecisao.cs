namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Monolito.Persistencia;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDaImportacaoDeNotasDeTeste;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDoCalculoPelaRota;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.EsperaPeloConsumoDaConfirmacao;

/// <summary>
/// A confirmação ao mesmo tempo que a importação de notas e que a decisão de um conflito do INEP. A primeira operação é retida depois de
/// gravar e antes de terminar a transação; a segunda chega, espera por ela e decide com o que ficou gravado.
/// </summary>
public sealed partial class ConfirmacaoDaImportacaoDasNotasEndpointTests
{
    private const string TravaDoProcesso = "selecao.processos_seletivos";

    [Fact(DisplayName = "A importação que chega durante a confirmação espera por ela, e a confirmação deixa de valer")]
    public async Task Confirmar_ImportacaoChegaDurante_DeixaDeValer()
    {
        Cenario cenario = await _apoio.PrepararComNotasImportadasAsync();
        RetencaoDaConfirmacao retencao = RetencaoDaConfirmacao.DaConfirmacaoDasNotas();
        await using WebApplicationFactory<HostAssemblyMarker> host = HostQueRetem(retencao);
        using HttpClient cliente = host.CreateClient();

        await ConsumindoAsync(host, cenario.Processo.ProcessoId, () => ExigirUmaDuranteAOutraAsync(retencao, cenario,
            () => ConfirmarNoAsync(host, cenario), () => ImportarAsync(cliente, cenario, ArquivoComRedacaoDaSegundaPessoa("940"))));

        await ExigirConfirmacaoSemValorAsync(host, cenario, "ARQUIVO_RECEBIDO_DEPOIS");
    }

    [Fact(DisplayName = "A confirmação que chega durante a importação espera por ela e vale sobre as notas importadas")]
    public async Task Confirmar_DuranteAImportacao_EsperaPorEla()
    {
        Cenario cenario = await _apoio.PrepararAsync();
        await cenario.EnvioAsync();
        RetencaoDaConfirmacao retencao = RetencaoDaConfirmacao.DaImportacaoDeNotas();
        await using WebApplicationFactory<HostAssemblyMarker> host = HostQueRetem(retencao);
        using HttpClient cliente = host.CreateClient();

        // Sem esperar a importação, a confirmação seria recusada pela consulta ao INEP incompleta.
        await ConsumindoAsync(host, cenario.Processo.ProcessoId, () => ExigirUmaDuranteAOutraAsync(retencao, cenario,
            () => ImportarAsync(cliente, cenario, ArquivoComRedacaoDaSegundaPessoa("540")), () => ConfirmarNoAsync(host, cenario)));

        await ExigirConfirmacaoQueValeECalculoAsync(host, cenario);
    }

    [Fact(DisplayName = "A decisão de conflito que chega durante a confirmação espera por ela, e a confirmação deixa de valer")]
    public async Task Confirmar_DecisaoChegaDurante_DeixaDeValer()
    {
        (Cenario cenario, Guid ocorrencia) = await PrepararComConflitoAsync();
        RetencaoDaConfirmacao retencao = RetencaoDaConfirmacao.DaConfirmacaoDasNotas();
        await using WebApplicationFactory<HostAssemblyMarker> host = HostQueRetem(retencao);
        using HttpClient cliente = host.CreateClient();
        await ExigirAceitaAsync(await EscolherLinhaAsync(cliente, cenario, ocorrencia, linha: 2));

        await ConsumindoAsync(host, cenario.Processo.ProcessoId, () => ExigirUmaDuranteAOutraAsync(retencao, cenario,
            () => ConfirmarNoAsync(host, cenario), () => EscolherLinhaAsync(cliente, cenario, ocorrencia, linha: 3)));

        await ExigirConfirmacaoSemValorAsync(host, cenario, "CONFLITO_DECIDIDO_DEPOIS");
    }

    [Fact(DisplayName = "A confirmação que chega durante a decisão de conflito espera por ela e vale sobre a linha escolhida")]
    public async Task Confirmar_DuranteADecisao_EsperaPorEla()
    {
        (Cenario cenario, Guid ocorrencia) = await PrepararComConflitoAsync();
        RetencaoDaConfirmacao retencao = RetencaoDaConfirmacao.DaDecisaoDoConflito();
        await using WebApplicationFactory<HostAssemblyMarker> host = HostQueRetem(retencao);
        using HttpClient cliente = host.CreateClient();
        // Sem esperar a decisão, a confirmação seria recusada como esta.
        (await CorpoAsync(await ConfirmarNoAsync(host, cenario), HttpStatusCode.UnprocessableEntity))
            .GetRawText().Should().Contain(CalculoDaClassificacaoErrorCodes.ConflitoDoInepPendente);

        await ConsumindoAsync(host, cenario.Processo.ProcessoId, () => ExigirUmaDuranteAOutraAsync(retencao, cenario,
            () => EscolherLinhaAsync(cliente, cenario, ocorrencia, linha: 2), () => ConfirmarNoAsync(host, cenario)));

        await ExigirConfirmacaoQueValeECalculoAsync(host, cenario);
    }

    [Fact(DisplayName = "Depois do período da fase, a confirmação é aceita, e a importação de arquivo continua recusada")]
    public async Task Confirmar_DepoisDoPeriodoDaFase_Aceita()
    {
        Cenario cenario = await _apoio.PrepararComNotasImportadasAsync();
        await using WebApplicationFactory<HostAssemblyMarker> depoisDoPeriodo =
            HostComCalculoDeTeste.Criar(fixture, umaOpcao: true, ajustar: ComAImportacaoEncerrada);
        using HttpClient cliente = depoisDoPeriodo.CreateClient();

        using HttpResponseMessage importacao = await ImportarAsync(cliente, cenario, ArquivoComRedacaoDaSegundaPessoa("900"));
        (await CorpoAsync(importacao, HttpStatusCode.UnprocessableEntity)).GetRawText()
            .Should().Contain("uniplus.selecao.notas_do_enem.fora_do_periodo_da_fase");
        await CorpoAsync(await ConfirmarNoAsync(depoisDoPeriodo, cenario), HttpStatusCode.Created);
        await AguardarCalculoAsync(cenario);
    }

    private WebApplicationFactory<HostAssemblyMarker> HostQueRetem(RetencaoDaConfirmacao retencao) =>
        EsperaPelaTravaNoHost.Derivar(HostComCalculoDeTeste.Criar(fixture, umaOpcao: true)).WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(servicos => servicos.ConfigureDbContext<MonolitoDbContext>(opcoes => opcoes.AddInterceptors(retencao))));

    // A primeira só é solta depois de o banco mostrar a segunda esperando pela transação dela.
    private async Task ExigirUmaDuranteAOutraAsync(RetencaoDaConfirmacao retencao, Cenario cenario,
        Func<Task<HttpResponseMessage>> primeira, Func<Task<HttpResponseMessage>> segunda)
    {
        retencao.Armar(cenario.Processo.ProcessoId);
        Task<HttpResponseMessage> retida = primeira();
        Task<HttpResponseMessage>? seguinte = null;
        try
        {
            int quemSegura = await retencao.AguardarRetidaAsync();
            seguinte = segunda();
            await SessaoEsperandoBloqueio.AguardarBloqueadaPorAsync(fixture.Factory.Services, quemSegura, TravaDoProcesso);
        }
        finally { retencao.Liberar(); }
        await ExigirAceitaAsync(await retida);
        await ExigirAceitaAsync(await seguinte!);
    }

    private static async Task ExigirAceitaAsync(HttpResponseMessage resposta)
    {
        using (resposta)
            resposta.IsSuccessStatusCode.Should().BeTrue(await resposta.Content.ReadAsStringAsync());
    }

    // A fase da banca de importação é a que vai até 2100 no processo de teste; a versão publicada é lida com ela já encerrada.
    private static ConfiguracaoPublicada ComAImportacaoEncerrada(ConfiguracaoPublicada publicada) => new(
        new CronogramaDeclarado(publicada.Cronograma.Localidade, publicada.Cronograma.AlgoritmoContagemPrazo,
            [.. publicada.Cronograma.CronogramaFases.Select(static fase => fase.Fim?.Year == 2100 ? Encerrada(fase) : fase)]),
        publicada.Avaliacao, publicada.Vagas, publicada.Exigencias, publicada.Coleta, publicada.DivulgacaoETaxa,
        publicada.IdentificadorLegivel)
    {
        DatasDeReferenciaDosDados = publicada.DatasDeReferenciaDosDados,
        DonosDosDadosCalculados = publicada.DonosDosDadosCalculados,
    };

    private static FaseCronograma Encerrada(FaseCronograma fase) => FaseCronograma.Reidratar(
        fase.Chave,
        fase.Id,
        new OrigemDoTipoDeFase(fase.TipoFaseOrigemId, fase.Codigo, fase.OrigemData, fase.AgrupaEtapas, fase.PermitePedidoDeReenvio,
            fase.ColetaInscricao, fase.ColetaSolicitacaoIsencao, fase.OrganizadaEmChamadas)
        { Nome = fase.TipoFaseNome },
        new DecisoesDeCronogramaDaFase(fase.Ordem, fase.Inicio, new DateTimeOffset(2025, 12, 31, 0, 0, 0, TimeSpan.Zero),
            fase.UnidadeResponsavel),
        new PublicacoesDaFase([.. fase.Produtos], fase.RegraRecurso),
        [.. fase.BancasRequeridas]);

    private Task<HttpResponseMessage> ConfirmarNoAsync(WebApplicationFactory<HostAssemblyMarker> host, Cenario cenario) =>
        EnviarAsync(Requisicao(HttpMethod.Post, Rota(cenario)), chave: null, host);

    private static byte[] ArquivoComRedacaoDaSegundaPessoa(string nota) =>
        ArquivoDoInepSintetico.Bytes([ArquivoDoInepSintetico.Linha(Pessoas[0], 1), LinhaDaSegundaPessoa(notaDeRedacao: nota)]);

    // As duas linhas da segunda pessoa divergem na Redação, e o conflito fica sem decisão.
    private async Task<(Cenario Cenario, Guid Ocorrencia)> PrepararComConflitoAsync()
    {
        Cenario cenario = await _apoio.PrepararAsync();
        await _apoio.ImportarLinhasAsync(cenario,
            ArquivoDoInepSintetico.Linha(Pessoas[0], 1), LinhaDaSegundaPessoa(), LinhaDaSegundaPessoa(notaDeRedacao: "940"));
        using HttpClient cliente = fixture.Factory.CreateClient();
        return (cenario, await ApoioDoConflito.OcorrenciaAsync(cliente, cenario));
    }

    private static Task<HttpResponseMessage> EscolherLinhaAsync(HttpClient cliente, Cenario cenario, Guid ocorrencia, int linha) =>
        ApoioDoConflito.DecidirAsync(cliente, cenario, ocorrencia, cenario.Processo.OfertaTecnologicaId,
            "A nota escolhida corresponde ao documento apresentado.", linha);

    private async Task<JsonElement> UltimaConfirmacaoAsync(WebApplicationFactory<HostAssemblyMarker> host, Cenario cenario) =>
        (await CorpoAsync(await EnviarAsync(Requisicao(HttpMethod.Get, Rota(cenario)), chave: null, host), HttpStatusCode.OK))
            .GetProperty("confirmacao");

    private async Task ExigirConfirmacaoSemValorAsync(WebApplicationFactory<HostAssemblyMarker> host, Cenario cenario, string motivo)
    {
        JsonElement confirmacao = await UltimaConfirmacaoAsync(host, cenario);
        confirmacao.GetProperty("vale").GetBoolean().Should().BeFalse();
        confirmacao.GetProperty("motivoDeNaoValer").GetProperty("codigo").GetString().Should().Be(motivo);
        (await CalculosAsync(cenario)).Should().BeEmpty();
        (await CorpoAsync(await PedirAsync(host, cenario), HttpStatusCode.UnprocessableEntity)).GetRawText().Should().Contain(NaoConfirmada);
    }

    private async Task ExigirConfirmacaoQueValeECalculoAsync(WebApplicationFactory<HostAssemblyMarker> host, Cenario cenario)
    {
        (await UltimaConfirmacaoAsync(host, cenario)).GetProperty("vale").GetBoolean().Should().BeTrue();
        (await CalculosAsync(cenario)).Should().ContainSingle();
    }
}
