namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Migrations.AtualizacaoDosProcessosPublicados;

using System.Net;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

[Collection("Atualizacao dos processos publicados")]
public sealed class RecusaDaHomologacaoPublicadaTests : IAsyncLifetime, IDisposable
{
    private readonly ApoioDaAtualizacaoDosProcessos _apoio = new();

    public Task InitializeAsync() => _apoio.InitializeAsync();
    public Task DisposeAsync() => _apoio.DisposeAsync();
    public void Dispose() => _apoio.Dispose();

    [Fact(DisplayName = "Retificar completando com o ciclo a fase de homologação já publicada recusa")]
    public async Task Retificar_ComCicloNaHomologacaoPublicada_Recusa()
    {
        (HostDaAtualizacao hostIniciado, HttpClient clienteCriado, string[] processos) = await _apoio.PrepararProcessosAsync();
        await using HostDaAtualizacao host = hostIniciado;
        using HttpClient cliente = clienteCriado;
        Guid processo = Guid.Parse(processos[0]);
        JsonObject corpo = await RetificacaoAposAtualizacao.PrepararSemCicloAsync(cliente, host.Servicos, processo);
        await RetificacaoAposAtualizacao.CompletarFasePublicadaAsync(host.Servicos, corpo["configuracao"]!.AsObject());
        int antes = await _apoio.ContarVersoesAsync(processo);
        using HttpResponseMessage resposta = await EnvioUnicoDaRetificacaoDeTeste.EnviarAsync(cliente, processo, corpo);
        string conteudo = await resposta.Content.ReadAsStringAsync();
        ConferirRecusa(resposta.StatusCode, conteudo);
        (await _apoio.ContarVersoesAsync(processo)).Should().Be(antes, conteudo);
    }

    private static void ConferirRecusa(HttpStatusCode status, string conteudo)
    {
        const string codigo = "uniplus.selecao.retificacao.alteracao_ainda_nao_aceita";
        status.Should().Be(HttpStatusCode.UnprocessableEntity, conteudo);
        JsonNode resposta = JsonNode.Parse(conteudo)!;
        const string preliminar = "uniplus.selecao.homologacao_das_inscricoes.resultado_preliminar_ausente";
        resposta["code"]!.GetValue<string>().Should().Be(preliminar, conteudo);
        resposta["errors"]!.AsArray().Should().Contain(erro => erro!["code"]!.GetValue<string>() == preliminar, conteudo);
        resposta["errors"]!.AsArray().Should().Contain(erro => erro!["field"]!.GetValue<string>() == "/cronograma/fases/1/publicacoesPrevistas/1"
            && erro["code"]!.GetValue<string>() == codigo, conteudo);
    }
}
