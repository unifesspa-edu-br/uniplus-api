namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using System.Diagnostics;
using System.Globalization;
using System.Net;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Npgsql;

using Outbox.Cascading;

using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDaImportacaoDeNotasDeTeste;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDoCalculoPelaRota;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ConfirmacaoDaImportacaoDasNotasEndpointTests;

/// <summary>
/// Confirma a importação, espera o cálculo que ela inicia, consulta a situação e o andamento e calcula à mão, informando uma linha por
/// número medido. Só o estado final errado reprova.
/// </summary>
internal sealed class PercursoMedido(CascadingFixture fixture, HostMedido medido, int inscricoes, Action<string> informar)
{
    private const string Conta = "marlene.medicao";
    private readonly ApoioDoCalculoPelaRota _apoio = new(fixture);

    internal async Task PercorrerAsync()
    {
        long inicio = Stopwatch.GetTimestamp();
        Cenario cenario = await PreparacaoDoCalculoComVolume.PrepararAsync(fixture, Conta, inscricoes);
        Informar("preparação (inscrições, envio e retorno do INEP), fora da medição", Milissegundos(inicio, Stopwatch.GetTimestamp()), "ms");
        await ConfirmarEConsumirAsync(cenario);
        await ConsultarAsync(cenario);
        await CalcularAMaoAsync(cenario);
    }

    private async Task ConfirmarEConsumirAsync(Cenario cenario)
    {
        long mortas = await MensagensNaFilaDeErrosAsync();
        Dictionary<string, long> antes = await LinhasAsync();
        medido.Cronometro.Zerar();
        long envio = await ConfirmarAsync(cenario);
        (long visto, _, _) = await MedirEtapaAsync("espera do consumidor", () => AguardarCalculoAsync(cenario, mortas));
        InformarConsumidor(envio, visto);
        await ConferirEstadoAsync(cenario, calculos: 1, mortas);
        await InformarLinhasAsync(antes);
    }

    // Devolve o instante do envio. A memória em repouso antes dele vale também para o consumidor, que começa em seguida.
    private async Task<long> ConfirmarAsync(Cenario cenario)
    {
        using HttpClient cliente = PreparacaoDoCalculoComVolume.SemPrazo(medido.Host);
        using HttpRequestMessage pedido = Requisicao(HttpMethod.Post, Rota(cenario));
        pedido.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.NewGuid().ToString());
        InformarRepouso("POST de confirmar e consumidor");
        (HttpResponseMessage resposta, long envio, _) = await MedirEtapaAsync("POST de confirmar", () => cliente.SendAsync(pedido));
        using (resposta) resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
        return envio;
    }

    // Devolve o instante em que o cálculo apareceu no banco, ou em que a mensagem chegou à fila de erros.
    private async Task<long> AguardarCalculoAsync(Cenario cenario, long mortas)
    {
        using CancellationTokenSource prazo = new(TimeSpan.FromMinutes(20));
        await EsperaPorCondicao.AguardarAsync(
            async _ => await CalculosAsync(cenario) > 0 || await MensagensNaFilaDeErrosAsync() > mortas,
            prazo.Token, intervaloEmMilissegundos: 200);
        long visto = Stopwatch.GetTimestamp();
        // A marca do fim da transação é posta logo depois de ela ficar visível.
        await Task.Delay(TimeSpan.FromSeconds(1), prazo.Token);
        return visto;
    }

    private void InformarConsumidor(long envio, long visto)
    {
        InstantesDoCalculo lidos = medido.Cronometro.Lidos;
        Informar("consumidor: vezes em que recebeu a mensagem", lidos.Entregas, "vez(es)");
        Informar("do envio do POST de confirmar ao início do consumidor", Milissegundos(envio, lidos.Consumidor), "ms");
        Informar("do envio do POST de confirmar ao cálculo visto no banco (consulta a cada 200 ms)", Milissegundos(envio, visto), "ms");
        InformarSeparacao("consumidor", lidos.Consumidor, lidos.Confirmado);
    }

    private void InformarSeparacao(string etapa, long inicio, long fim)
    {
        InstantesDoCalculo lidos = medido.Cronometro.Lidos;
        Informar($"{etapa}: total", Milissegundos(inicio, fim), "ms");
        Informar($"{etapa}: ler, conferir e classificar", Milissegundos(inicio, lidos.Classificado), "ms");
        Informar($"{etapa}: gravar (as três linhas seguintes)", Milissegundos(lidos.Classificado, fim), "ms");
        Informar($"{etapa}: gravar, montar o cálculo e passá-lo ao EF", Milissegundos(lidos.Classificado, lidos.AntesDeSalvar), "ms");
        Informar($"{etapa}: gravar, SaveChanges", Milissegundos(lidos.AntesDeSalvar, lidos.Salvo), "ms");
        Informar($"{etapa}: gravar, confirmar a transação e encerrar", Milissegundos(lidos.Salvo, fim), "ms");
    }

    private async Task ConsultarAsync(Cenario cenario)
    {
        using HttpClient cliente = PreparacaoDoCalculoComVolume.SemPrazo(medido.Host);
        await ConsultarAsync("GET situação da importação", () => ObterComoPresidenteAsync(cliente, Rota(cenario)));
        await ConsultarAsync("GET andamento do cálculo", () => ObterComoPresidenteAsync(cliente, RotaDoAndamento(cenario)));
        await ConsultarAsync("GET situação do cálculo", () => EnviarAsync(cliente, HttpMethod.Get, $"{RotaDosCalculos(cenario)}/situacao", Conta, chave: null));
    }

    private async Task ConsultarAsync(string etapa, Func<Task<HttpResponseMessage>> pedir)
    {
        InformarRepouso(etapa);
        (HttpResponseMessage resposta, _, _) = await MedirEtapaAsync(etapa, pedir);
        using (resposta) resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
    }

    private static async Task<HttpResponseMessage> ObterComoPresidenteAsync(HttpClient cliente, string rota)
    {
        using HttpRequestMessage pedido = Requisicao(HttpMethod.Get, rota);
        return await cliente.SendAsync(pedido);
    }

    private async Task CalcularAMaoAsync(Cenario cenario)
    {
        long mortas = await MensagensNaFilaDeErrosAsync();
        await TrocarUmNascimentoAsync(cenario);
        using HttpClient cliente = PreparacaoDoCalculoComVolume.SemPrazo(medido.Host);
        medido.Cronometro.Zerar();
        InformarRepouso("POST de calcular à mão");
        (HttpResponseMessage resposta, long inicio, long fim) = await MedirEtapaAsync("POST de calcular à mão",
            () => EnviarAsync(cliente, HttpMethod.Post, RotaDosCalculos(cenario), Conta, Guid.NewGuid().ToString()));
        InformarSeparacao("POST de calcular à mão", inicio, fim);
        using (resposta) resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
        await ConferirEstadoAsync(cenario, calculos: 2, mortas);
    }

    // Um dado que o cálculo lê muda, e o pedido à mão grava um cálculo novo em vez de devolver o que existe.
    private async Task TrocarUmNascimentoAsync(Cenario cenario)
    {
        Guid inscricao = cenario.Inscricoes[0];
        int trocadas = await _apoio.NoBancoAsync(db => db.RespostasDaInscricao
            .Where(r => r.InscricaoId == inscricao && r.DadoCodigo == "DATA_NASCIMENTO")
            .ExecuteUpdateAsync(static s => s.SetProperty(static r => r.ValorData, new DateOnly(1949, 12, 31))));
        trocadas.Should().Be(1);
    }

    // Em repouso é depois de uma coleta completa, fora do tempo medido.
    private void InformarRepouso(string etapa)
    {
        long gerenciada = GC.GetTotalMemory(forceFullCollection: true);
        Informar($"{etapa}: memória em repouso antes", Megabytes(Environment.WorkingSet), "MB");
        Informar($"{etapa}: memória gerenciada em repouso antes", Megabytes(gerenciada), "MB");
    }

    // O pico é o da etapa, amostrado; o do processo é o acumulado desde que ele começou.
    private async Task<(T Valor, long Inicio, long Fim)> MedirEtapaAsync<T>(string etapa, Func<Task<T>> executar)
    {
        using AmostraDeMemoria amostra = new();
        long inicio = Stopwatch.GetTimestamp();
        T valor = await executar();
        long fim = Stopwatch.GetTimestamp();
        Informar($"{etapa}: tempo", Milissegundos(inicio, fim), "ms");
        Informar($"{etapa}: pico de memória na etapa", Megabytes(await amostra.EncerrarAsync()), "MB");
        InformarPicoDoProcesso(etapa);
        return (valor, inicio, fim);
    }

    private void InformarPicoDoProcesso(string etapa)
    {
        using Process processo = Process.GetCurrentProcess();
        Informar($"{etapa}: pico do processo desde que começou", Megabytes(processo.PeakWorkingSet64), "MB");
    }

    private async Task ConferirEstadoAsync(Cenario cenario, int calculos, long mortas)
    {
        (await CalculosAsync(cenario)).Should().Be(calculos, "cada pedido grava o cálculo uma vez só");
        (await MensagensNaFilaDeErrosAsync()).Should().Be(mortas, "nenhuma mensagem vai para a fila de erros");
    }

    private Task<int> CalculosAsync(Cenario cenario) => _apoio.NoBancoAsync(db => db.CalculosDaClassificacao
        .CountAsync(c => c.ProcessoSeletivoId == cenario.Processo.ProcessoId));

    private Task<long> MensagensNaFilaDeErrosAsync() => ContarAsync("wolverine.wolverine_dead_letters");

    private async Task<Dictionary<string, long>> LinhasAsync()
    {
        Dictionary<string, long> linhas = [];
        foreach (string tabela in CenarioDoCalculoDaClassificacao.Tabelas)
            linhas[tabela] = await ContarAsync($"selecao.{tabela}");
        return linhas;
    }

    private async Task<long> ContarAsync(string tabela)
    {
        await using NpgsqlConnection conexao = new(fixture.ConnectionString);
        await conexao.OpenAsync();
        await using NpgsqlCommand comando = new($"SELECT count(*) FROM {tabela}", conexao);
        return (long)(await comando.ExecuteScalarAsync() ?? 0L);
    }

    // O que o primeiro cálculo gravou: dá a escala para comparar com a medição que só grava.
    private async Task InformarLinhasAsync(Dictionary<string, long> antes)
    {
        foreach ((string tabela, long depois) in await LinhasAsync())
            Informar($"linhas gravadas em {tabela}", depois - antes[tabela], "linhas");
    }

    private void Informar(string nome, long valor, string unidade) =>
        informar(string.Create(CultureInfo.InvariantCulture, $"[{inscricoes} inscrições] {nome}: {valor} {unidade}"));

    private static long Megabytes(long bytes) => bytes / 1_048_576;

    // -1 quando um dos dois instantes não foi observado.
    private static long Milissegundos(long de, long ate) =>
        de == 0 || ate == 0 ? -1 : (long)Stopwatch.GetElapsedTime(de, ate).TotalMilliseconds;
}
