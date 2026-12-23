namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using System.Net;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;

using Unifesspa.UniPlus.Host;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDaImportacaoDeNotasDeTeste;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDoCalculoPelaRota;

public sealed partial class ConfirmacaoDaImportacaoDasNotasEndpointTests
{
    [Fact(DisplayName = "Duas confirmações ao mesmo tempo gravam uma só, e o cálculo é feito uma vez")]
    public async Task Confirmar_DuasAoMesmoTempo_GravaUma()
    {
        Cenario cenario = await _apoio.PrepararComNotasAsync();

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
        TaskCompletionSource parou = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource concluir = new(TaskCreationOptions.RunContinuationsAsynchronously);
        await using WebApplicationFactory<HostAssemblyMarker> host = HostComCalculoDeTeste.Criar(fixture, umaOpcao: true, antesDeGravar: _ =>
        {
            parou.TrySetResult();
            return concluir.Task;
        });
        Cenario cenario = await _apoio.PrepararComNotasAsync();
        await CorpoAsync(await EnviarAsync(Requisicao(HttpMethod.Post, Rota(cenario)), chave: null, host), HttpStatusCode.Created);

        try { await ConferirDuranteOCalculoAsync(cenario, parou.Task); }
        finally { concluir.TrySetResult(); }

        await AguardarCalculoAsync(cenario);
    }

    private async Task ConferirDuranteOCalculoAsync(Cenario cenario, Task parou)
    {
        await parou.WaitAsync(TimeSpan.FromSeconds(60));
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
        Cenario cenario = await _apoio.PrepararComNotasAsync(desempataPorIdoso: true);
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
