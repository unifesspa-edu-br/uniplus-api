namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using System.Net;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDaImportacaoDeNotasDeTeste;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDoCalculoPelaRota;

public sealed partial class ConfirmacaoDaImportacaoDasNotasEndpointTests
{
    [Fact(DisplayName = "Duas confirmações ao mesmo tempo gravam uma só, e o cálculo é feito uma vez")]
    public async Task Confirmar_DuasAoMesmoTempo_GravaUma()
    {
        Cenario cenario = await _apoio.PrepararComNotasImportadasAsync();

        HttpResponseMessage[] respostas = await Task.WhenAll(ConfirmarAsync(cenario), ConfirmarAsync(cenario));

        HttpStatusCode[] situacoes = [.. respostas.Select(static resposta => resposta.StatusCode)];
        foreach (HttpResponseMessage resposta in respostas) resposta.Dispose();
        situacoes.Should().ContainSingle(static situacao => situacao == HttpStatusCode.Created);
        situacoes.Should().OnlyContain(static situacao =>
            situacao == HttpStatusCode.Created || situacao == HttpStatusCode.OK || situacao == HttpStatusCode.ServiceUnavailable);
        (await GravadasAsync(cenario)).Should().ContainSingle();
        await AguardarCalculoAsync(cenario);
        (await CalculosAsync(cenario)).Should().ContainSingle();
    }

    [Fact(DisplayName = "Durante o cálculo iniciado pela confirmação, quem só decide sobre o processo não espera, e importar notas é recusado")]
    public async Task Confirmar_CalculoEmAndamento_SoImpedeQuemMudaOsDados()
    {
        Cenario cenario = await _apoio.PrepararComNotasImportadasAsync();

        await ConfirmarEPararOCalculoAsync(cenario, () => ConferirDuranteOCalculoAsync(cenario));
    }

    // Sem desempate por idade, o cálculo não grava dado na inscrição e não confere a revisão dela: só a trava impede a mudança.
    [Fact(DisplayName = "Durante o cálculo iniciado pela confirmação, cancelar a inscrição é recusado, e ela continua no resultado")]
    public async Task Confirmar_CancelamentoDuranteOCalculo_EsperaOCalculo()
    {
        Cenario cenario = await _apoio.PrepararComNotasImportadasAsync();

        await ConfirmarEPararOCalculoAsync(cenario, async () => await DeveSerEsperaEsgotadaAsync(await CancelarAsync(cenario)));

        (await _apoio.GravadosAsync(cenario)).Should().ContainSingle()
            .Which.Inscricoes.Select(static inscricao => inscricao.InscricaoId).Should().BeEquivalentTo(cenario.Inscricoes.Values);
        // Com o cálculo concluído, o mesmo pedido já não espera e chega à regra: o cálculo só é feito com as inscrições encerradas.
        (await CorpoAsync(await CancelarAsync(cenario), HttpStatusCode.UnprocessableEntity))
            .GetProperty("code").GetString().Should().Be("uniplus.selecao.inscricao.fora_do_periodo");
    }

    // Pelo host da fixture, que já está no ar: ao subir durante o cálculo, a aplicação recria gatilhos e esperaria a transação dele.
    private Task<HttpResponseMessage> CancelarAsync(Cenario cenario)
    {
        HttpRequestMessage pedido = Requisicao(HttpMethod.Post, $"/api/selecao/processos-seletivos/{cenario.Processo.ProcessoId}/inscricao/cancelamento");
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, $"conta-{cenario.Inscricoes[0]:N}");
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.CpfHeader, Pessoas[0].Cpf);
        pedido.Headers.TryAddWithoutValidation("If-Match", "\"qualquer\"");
        return EnviarAsync(pedido, chave: null, fixture.Factory);
    }

    private async Task ConfirmarEPararOCalculoAsync(Cenario cenario, Func<Task> durante)
    {
        TaskCompletionSource parou = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource concluir = new(TaskCreationOptions.RunContinuationsAsynchronously);
        await using WebApplicationFactory<HostAssemblyMarker> host = HostComCalculoDeTeste.Criar(fixture, umaOpcao: true, antesDeGravar: _ =>
        {
            parou.TrySetResult();
            return concluir.Task;
        });
        await CorpoAsync(await EnviarAsync(Requisicao(HttpMethod.Post, Rota(cenario)), chave: null, host), HttpStatusCode.Created);

        try { await DepoisDeParadoAsync(parou.Task, durante); }
        finally { concluir.TrySetResult(); }

        await AguardarCalculoAsync(cenario);
    }

    private static async Task DepoisDeParadoAsync(Task parou, Func<Task> durante)
    {
        await parou.WaitAsync(TimeSpan.FromSeconds(60));
        await durante();
    }

    private async Task ConferirDuranteOCalculoAsync(Cenario cenario)
    {
        await _apoio.TravarParaLeituraSemEsperarAsync(cenario);
        using HttpClient cliente = fixture.Factory.CreateClient();
        byte[] arquivo = ArquivoDoInepSintetico.Bytes([ArquivoDoInepSintetico.Linha(Pessoas[0], 1)]);
        await DeveSerEsperaEsgotadaAsync(await ImportarAsync(cliente, cenario, arquivo));
        (await CalculosAsync(cenario)).Should().BeEmpty();
    }

    [Fact(DisplayName = "Se uma inscrição muda durante o cálculo iniciado pela confirmação, ele é refeito sozinho e grava um só")]
    public async Task Confirmar_InscricaoMudaDuranteOCalculo_RefazSozinho()
    {
        int tentativas = 0;
        // O desempate por idade faz o cálculo gravar a faixa etária, e é por essa gravação que ele percebe a mudança.
        Cenario cenario = await _apoio.PrepararComNotasImportadasAsync(desempataPorIdoso: true);
        await using WebApplicationFactory<HostAssemblyMarker> host = HostComCalculoDeTeste.Criar(fixture, umaOpcao: true,
            antesDeAvancarAsRevisoes: () => Interlocked.Increment(ref tentativas) == 1
                ? _apoio.AvancarRevisaoSemEsperarAsync(cenario.Inscricoes[0])
                : Task.CompletedTask);

        await CorpoAsync(await EnviarAsync(Requisicao(HttpMethod.Post, Rota(cenario)), chave: null, host), HttpStatusCode.Created);
        await AguardarCalculoAsync(cenario);

        tentativas.Should().Be(2);
        (await CalculosAsync(cenario)).Should().ContainSingle();
        (await GravadasAsync(cenario)).Should().ContainSingle();
    }
}
