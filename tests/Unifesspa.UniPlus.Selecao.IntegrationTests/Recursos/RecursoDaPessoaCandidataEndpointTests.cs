namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using static Unifesspa.UniPlus.Testes.Compartilhado.RecursoContraAClassificacaoDoPsr;

/// <summary>A pessoa candidata consulta, apresenta e altera o recurso pela API, com o edital do PSR e o banco real.</summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "OutboxCapability")]
public sealed class RecursoDaPessoaCandidataEndpointTests(CascadingFixture fixture)
{
    private const string OutroTexto = "Peço também a revisão do peso da prova de matemática.\n\nPeço a revisão.\r\nSegue o motivo.";

    [Fact(DisplayName = "A pessoa vê o prazo, recebe o formulário, apresenta, altera e tira o comprovante de cada versão")]
    public async Task CaminhoCompleto()
    {
        await using CenarioDoRecursoPeloEndpoint cenario = await CenarioDoRecursoPeloEndpoint.CriarAsync(fixture);
        JsonElement prazo = (await Ler(cenario.ListarAsync())).EnumerateArray().Should().ContainSingle().Subject;
        prazo.GetProperty("podeApresentar").GetBoolean().Should().BeTrue();
        await Ler(cenario.ObterFormularioAsync());

        JsonElement recibo = await Ler(cenario.ApresentarAsync(Pedido()), HttpStatusCode.Created);
        cenario.Relogio.Advance(TimeSpan.FromMinutes(5));
        JsonElement alterado = await Ler(cenario.AlterarAsync(Pedido(OutroTexto), "\"1\""));

        (recibo.GetProperty("versao").GetInt32(), alterado.GetProperty("versao").GetInt32()).Should().Be((1, 2));
        await ConferirAUltimaVersaoAsync(cenario);
        await ConferirOComprovanteAsync(cenario, versao: 1, vale: false, Texto, recibo);
        await ConferirOComprovanteAsync(cenario, versao: 2, vale: true, OutroTexto, alterado);
    }

    [Fact(DisplayName = "O reenvio devolve o mesmo recibo, com a mesma chave e com outra")]
    public async Task Reenvio_DevolveOMesmoRecibo()
    {
        await using CenarioDoRecursoPeloEndpoint cenario = await CenarioDoRecursoPeloEndpoint.CriarAsync(fixture);
        string chave = Guid.CreateVersion7().ToString("N");
        JsonElement primeiro = await Ler(cenario.ApresentarAsync(Pedido(), chave), HttpStatusCode.Created);

        JsonElement mesmaChave = await Ler(cenario.ApresentarAsync(Pedido(), chave), HttpStatusCode.Created);
        JsonElement outraChave = await Ler(cenario.ApresentarAsync(Pedido()));

        JsonElement.DeepEquals(mesmaChave, primeiro).Should().BeTrue();
        JsonElement.DeepEquals(outraChave, primeiro).Should().BeTrue();
    }

    [Fact(DisplayName = "Outra pessoa autenticada não encontra o recurso")]
    public async Task OutraPessoa_NaoEncontra()
    {
        await using CenarioDoRecursoPeloEndpoint cenario = await CenarioDoRecursoPeloEndpoint.CriarAsync(fixture);
        await Ler(cenario.ApresentarAsync(Pedido()), HttpStatusCode.Created);

        using HttpResponseMessage resposta = await cenario.ObterComoOutraPessoaAsync();

        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact(DisplayName = "O pedido que esperou uma retificação além do fim do prazo é recusado: o instante é lido depois da espera")]
    public async Task EsperaPassouDoFim_RecusaForaDoPrazo()
    {
        await using CenarioDoRecursoPeloEndpoint cenario = await CenarioDoRecursoPeloEndpoint.CriarAsync(fixture);
        cenario.Relogio.SetUtcNow(Fim.AddMinutes(-1));
        await using SessaoQueRetemProcessoOuRascunho retificacao = await SessaoQueRetemProcessoOuRascunho.AbrirAsync(cenario.Conexao, cenario.ProcessoId);
        Task<HttpResponseMessage> envio = cenario.ApresentarAsync(Pedido());
        await retificacao.AguardarOperacaoEsperandoAsync();
        cenario.Relogio.SetUtcNow(Fim);
        await retificacao.LiberarAsync();

        JsonElement problema = await Ler(envio, HttpStatusCode.UnprocessableEntity);

        problema.ToString().Should().Contain(RecursoErrorCodes.ForaDoPrazo);
    }

    [Fact(DisplayName = "De duas apresentações simultâneas com conteúdos diferentes, uma é gravada e a outra recebe o conflito")]
    public async Task ApresentacoesSimultaneas_UmaGravada()
    {
        await using CenarioDoRecursoPeloEndpoint cenario = await CenarioDoRecursoPeloEndpoint.CriarAsync(fixture);

        HttpStatusCode[] respostas = await SimultaneasAsync(cenario, texto => cenario.ApresentarAsync(Pedido(texto)));

        respostas.Should().BeEquivalentTo([HttpStatusCode.Created, HttpStatusCode.Conflict]);
        (await Ler(cenario.ListarVersoesAsync())).GetArrayLength().Should().Be(1);
    }

    [Fact(DisplayName = "De duas alterações simultâneas da mesma versão, uma é gravada e a outra recusada")]
    public async Task AlteracoesSimultaneas_UmaGravada()
    {
        await using CenarioDoRecursoPeloEndpoint cenario = await CenarioDoRecursoPeloEndpoint.CriarAsync(fixture);
        // Sem publicar a mensagem, porque o consumidor também esperaria a trava e seria contado como um dos dois pedidos.
        await cenario.GravarSemPublicarAsync("Peço a revisão da minha classificação.");

        HttpStatusCode[] respostas = await SimultaneasAsync(cenario, texto => cenario.AlterarAsync(Pedido(texto), "\"1\""));

        respostas.Should().ContainSingle(static codigo => codigo == HttpStatusCode.OK);
        respostas.Should().ContainSingle(static codigo => codigo == HttpStatusCode.Conflict || codigo == HttpStatusCode.PreconditionFailed);
        (await Ler(cenario.ListarVersoesAsync())).GetArrayLength().Should().Be(2);
    }

    /// <summary>Envia os dois pedidos enquanto o processo está travado, para que os dois sigam juntos quando a trava é liberada.</summary>
    private static async Task<HttpStatusCode[]> SimultaneasAsync(CenarioDoRecursoPeloEndpoint cenario, Func<string, Task<HttpResponseMessage>> enviar)
    {
        await using SessaoQueRetemProcessoOuRascunho trava = await SessaoQueRetemProcessoOuRascunho.AbrirAsync(cenario.Conexao, cenario.ProcessoId);
        Task<HttpResponseMessage>[] envios = [enviar(Texto), enviar(OutroTexto)];
        await trava.AguardarOperacoesEsperandoAsync(envios.Length);
        await trava.LiberarAsync();
        HttpResponseMessage[] respostas = await Task.WhenAll(envios);
        HttpStatusCode[] codigos = [.. respostas.Select(static resposta => resposta.StatusCode)];
        Array.ForEach(respostas, static resposta => resposta.Dispose());

        return codigos;
    }

    private static async Task ConferirAUltimaVersaoAsync(CenarioDoRecursoPeloEndpoint cenario)
    {
        using HttpResponseMessage resposta = await cenario.ObterAsync();
        JsonElement recurso = await CenarioDoRecursoPeloEndpoint.LerAsync(resposta, HttpStatusCode.OK);

        resposta.Headers.ETag!.Tag.Should().Be("\"2\"");
        recurso.GetProperty("respostas").GetProperty(Justificativa).GetString().Should().Be(OutroTexto);
    }

    private static async Task ConferirOComprovanteAsync(
        CenarioDoRecursoPeloEndpoint cenario, int versao, bool vale, string texto, JsonElement recibo)
    {
        JsonElement comprovante = await Ler(cenario.ObterComprovanteAsync(versao));

        comprovante.GetProperty("vale").GetBoolean().Should().Be(vale);
        comprovante.GetProperty("codigoDeVerificacao").GetString().Should().Be(recibo.GetProperty("codigoDeVerificacao").GetString());
        comprovante.GetProperty("secoes").EnumerateArray().SelectMany(static secao => secao.GetProperty("itens").EnumerateArray())
            .Should().Contain(item => item.GetProperty("valor").GetString() == texto);
    }

    private static async Task<JsonElement> Ler(Task<HttpResponseMessage> envio, HttpStatusCode esperado = HttpStatusCode.OK)
    {
        using HttpResponseMessage resposta = await envio;
        return await CenarioDoRecursoPeloEndpoint.LerAsync(resposta, esperado);
    }
}
