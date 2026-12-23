namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

using Outbox.Cascading;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDaImportacaoDeNotasDeTeste;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ProcessoDoEnemPublicadoDeTeste;
using static Unifesspa.UniPlus.Testes.Compartilhado.ArquivoDoInepSintetico;

/// <summary>
/// A importação do retorno do INEP pela API, sobre um certame publicado de verdade e inscrições
/// reais gravadas: os lotes, a atualização por inscrição, a recusa do arquivo fora do leiaute sem
/// gravar nada, a recusa sem autorização e os três 413.
/// </summary>
[Collection(CascadingCollection.Name)]
public sealed class ImportacaoDeNotasEndpointTests
{
    private readonly CascadingFixture _fixture;
    private readonly ApoioDaImportacaoDeNotasDeTeste _apoio;

    public ImportacaoDeNotasEndpointTests(CascadingFixture fixture)
    {
        _fixture = fixture;
        _apoio = new ApoioDaImportacaoDeNotasDeTeste(fixture);
    }

    [Fact(DisplayName = "sem token é 401 e o administrador da plataforma sem concessão é 404")]
    public async Task Importar_SemAutorizacao_Recusa()
    {
        Cenario cenario = await _apoio.NovoCenarioAsync(0);
        using HttpClient client = _fixture.Factory.CreateClient();

        using MultipartFormDataContent a = Formulario(Arquivo(0));
        using HttpRequestMessage semToken = Requisicao(HttpMethod.Post, cenario.Base, a, papel: null);
        using MultipartFormDataContent b = Formulario(Arquivo(0));
        using HttpRequestMessage semConcessao = Requisicao(HttpMethod.Post, cenario.Base, b, papel: "plataforma-admin");
        semConcessao.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, "diogo.souza");

        (await client.SendAsync(semToken)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await client.SendAsync(semConcessao)).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact(DisplayName = "fluxo completo: importa, consulta, reimporta arquivos sem efeito novo")]
    public async Task Importar_FluxoCompleto()
    {
        Cenario cenario = await CriarCenarioComCancelamentoAsync();
        using HttpClient client = _fixture.Factory.CreateClient();
        byte[] primeiro = ArquivoComOcorrencias();
        byte[] segundo = Bytes([Linha(Pessoas[0], 1, ["700", "700", "700", "700", "700"])]);
        Guid primeiroId = await ConferirPrimeiraImportacaoAsync(client, cenario, primeiro);
        await ConferirConsultaEReimportacaoAsync(client, cenario, primeiro, primeiroId);
        Guid segundoId = await ConferirImportacaoQueAtualizaSomenteCpfsDoArquivoAsync(client, cenario, segundo);
        await ConferirListaDeLotesAsync(client, cenario, primeiroId, segundoId);
        HttpResponseMessage volta = await ImportarAsync(client, cenario, primeiro);
        volta.StatusCode.Should().Be(HttpStatusCode.OK);
        using JsonDocument importacaoOriginal = await LerAsync(volta);
        importacaoOriginal.RootElement.GetProperty("id").GetGuid().Should().Be(primeiroId);
        ConferirTotaisDaImportacao(importacaoOriginal.RootElement);
        (await QuantidadeDeLotesAsync(client, cenario)).Should().Be(2);
    }

    private async Task<Cenario> CriarCenarioComCancelamentoAsync()
    {
        Cenario cenario = await _apoio.NovoCenarioAsync(0, 1, 2, 3, 5);
        await _apoio.CancelarAposEnvioAsync(cenario, 5);
        return cenario;
    }

    private static byte[] ArquivoComOcorrencias()
    {
        string[] outraNota = ["100", "722.2", "833.3", "544.4", "960"];
        return Bytes([Linha(Pessoas[0], 1), LinhaDeAusente(Pessoas[1], 2), Linha(Pessoas[5], 3),
            Linha(Pessoas[3], 4), Linha(Pessoas[3], 4, outraNota)]);
    }

    private static async Task<Guid> ConferirPrimeiraImportacaoAsync(HttpClient client, Cenario cenario, byte[] arquivo)
    {
        HttpResponseMessage criado = await ImportarAsync(client, cenario, arquivo);
        criado.StatusCode.Should().Be(HttpStatusCode.Created, await criado.Content.ReadAsStringAsync());
        criado.Headers.Location.Should().NotBeNull();
        string corpo = await criado.Content.ReadAsStringAsync();
        corpo.Should().NotContain(Pessoas[0].Cpf).And.NotContain(Pessoas[5].Cpf).And.NotContain(Pessoas[3].Cpf);
        using JsonDocument lote = JsonDocument.Parse(corpo);
        ConferirTotaisDaImportacao(lote.RootElement);
        return lote.RootElement.GetProperty("id").GetGuid();
    }

    private static void ConferirTotaisDaImportacao(JsonElement lote)
    {
        lote.GetProperty("totalDeInscritosAtualizados").GetInt32().Should().Be(3);
        lote.EnumerateObject().Select(p => p.Name).Should().BeEquivalentTo(["id", "totalDeInscritosAtualizados", "recebimento"]);
    }

    private static void ConferirOcorrencias(JsonElement lote)
    {
        JsonElement[] ocorrencias = [.. lote.GetProperty("ocorrencias").EnumerateArray()];
        ocorrencias.Select(o => o.GetProperty("tipo").GetProperty("codigo").GetString()).Should().BeEquivalentTo(["LINHA_SEM_INSCRITO", "CONFLITO"]);
        ocorrencias.Single(o => o.GetProperty("tipo").GetProperty("codigo").GetString() == "LINHA_SEM_INSCRITO").GetProperty("numerosDasLinhas")
            .EnumerateArray().Select(n => n.GetInt32()).Should().Equal(3);
        ocorrencias.Single(o => o.GetProperty("tipo").GetProperty("codigo").GetString() == "CONFLITO").GetProperty("numerosDasLinhas")
            .EnumerateArray().Select(n => n.GetInt32()).Should().Equal(4, 5);
    }

    private static async Task ConferirConsultaEReimportacaoAsync(HttpClient client, Cenario cenario, byte[] arquivo, Guid primeiroId)
    {
        using HttpRequestMessage consulta = Requisicao(HttpMethod.Get, $"{cenario.Base}/{primeiroId}");
        HttpResponseMessage detalhe = await client.SendAsync(consulta);
        detalhe.StatusCode.Should().Be(HttpStatusCode.OK);
        using JsonDocument detalheDoLote = await LerAsync(detalhe);
        detalheDoLote.RootElement.GetProperty("ocorrencias").GetArrayLength().Should().Be(2);
        detalheDoLote.RootElement.TryGetProperty("vigente", out _).Should().BeFalse();
        detalheDoLote.RootElement.GetProperty("totalDeInscritosAtualizados").GetInt32().Should().Be(3);
        ConferirOcorrencias(detalheDoLote.RootElement);
        HttpResponseMessage repetido = await ImportarAsync(client, cenario, arquivo);
        repetido.StatusCode.Should().Be(HttpStatusCode.OK);
        using JsonDocument loteRepetido = await LerAsync(repetido);
        loteRepetido.RootElement.GetProperty("id").GetGuid().Should().Be(primeiroId);
        ConferirTotaisDaImportacao(loteRepetido.RootElement);
        (await QuantidadeDeLotesAsync(client, cenario)).Should().Be(1);
    }

    private async Task<Guid> ConferirImportacaoQueAtualizaSomenteCpfsDoArquivoAsync(HttpClient client, Cenario cenario, byte[] arquivo)
    {
        HttpResponseMessage substituto = await ImportarAsync(client, cenario, arquivo);
        substituto.StatusCode.Should().Be(HttpStatusCode.Created);
        using JsonDocument documento = await LerAsync(substituto);
        Guid segundoId = documento.RootElement.GetProperty("id").GetGuid();
        await using AsyncServiceScope scope = _fixture.Factory.Services.CreateAsyncScope();
        ILancamentosDeNotaReader leitor = scope.ServiceProvider.GetRequiredService<ILancamentosDeNotaReader>();
        IReadOnlyList<LancamentoVigente> vigentes = await leitor.ListarVigentesAsync(
            cenario.Processo.EtapaDoEnemId, [.. cenario.Inscricoes.Values]);
        vigentes.Should().HaveCount(10);
        vigentes.Where(l => l.InscricaoId == cenario.Inscricoes[0]).Should().HaveCount(5)
            .And.OnlyContain(l => l.LoteId == segundoId && l.Nota == 700m);
        vigentes.Where(l => l.InscricaoId == cenario.Inscricoes[1]).Should().HaveCount(5);
        return segundoId;
    }

    private static async Task ConferirListaDeLotesAsync(HttpClient client, Cenario cenario, Guid primeiroId, Guid segundoId)
    {
        using HttpRequestMessage requisicao = Requisicao(HttpMethod.Get, cenario.Base);
        using JsonDocument lista = await LerAsync(await client.SendAsync(requisicao));
        JsonElement[] lotes = [.. lista.RootElement.EnumerateArray()];
        lotes.Select(l => l.GetProperty("id").GetGuid()).Should().Equal(segundoId, primeiroId);
        foreach (JsonElement lote in lotes)
        {
            lote.TryGetProperty("vigente", out _).Should().BeFalse();
            lote.TryGetProperty("totalDeInscritosSemLinha", out _).Should().BeFalse();
        }
        lotes.Select(l => l.GetProperty("totalDeInscritosAtualizados").GetInt32()).Should().Equal(1, 3);
        lotes[0].TryGetProperty("ocorrencias", out JsonElement semOcorrencias).Should().BeTrue();
        semOcorrencias.ValueKind.Should().Be(JsonValueKind.Null);
    }

    [Fact(DisplayName = "arquivo fora do leiaute, com situação desconhecida, vazio ou de outro tipo é recusado e nenhum lote é criado")]
    public async Task Importar_ArquivoInvalido_NaoCriaLote()
    {
        Cenario cenario = await _apoio.NovoCenarioAsync(0);
        using HttpClient client = _fixture.Factory.CreateClient();

        HttpResponseMessage foraDoLeiaute = await ImportarAsync(client, cenario, Bytes([LinhaDe23Campos(Pessoas[0], 1)]));
        HttpResponseMessage situacao = await ImportarAsync(client, cenario, Bytes([Linha(Pessoas[0], 1, situacoes: ["7", "7", "7", "7", "5"])]));
        HttpResponseMessage pdf = await ImportarAsync(client, cenario, Arquivo(0), tipo: "application/pdf");
        HttpResponseMessage vazio = await ImportarSemArquivoAsync(client, cenario);

        await ConferirRecusaAsync(foraDoLeiaute, HttpStatusCode.UnprocessableEntity, "uniplus.selecao.notas_do_enem.arquivo_fora_do_leiaute");
        await ConferirRecusaAsync(situacao, HttpStatusCode.UnprocessableEntity, "uniplus.selecao.notas_do_enem.codigo_de_situacao_desconhecido");
        await ConferirRecusaAsync(pdf, HttpStatusCode.UnsupportedMediaType, "uniplus.selecao.notas_do_enem.tipo_de_arquivo_nao_aceito");
        await ConferirRecusaAsync(vazio, HttpStatusCode.UnprocessableEntity, "uniplus.selecao.notas_do_enem.arquivo_vazio");
        (await QuantidadeDeLotesAsync(client, cenario)).Should().Be(0);
    }

    [Fact(DisplayName = "recusas de linha e de célula trazem posição no arquivo")]
    public async Task Importar_ArquivoInvalido_InformaPosicao()
    {
        Cenario cenario = await _apoio.NovoCenarioAsync(0);
        using HttpClient client = _fixture.Factory.CreateClient();
        using HttpResponseMessage linha = await ImportarAsync(client, cenario, Bytes([LinhaDe23Campos(Pessoas[0], 1)]));
        using HttpResponseMessage celula = await ImportarAsync(client, cenario, Bytes([Linha(Pessoas[0], 1, situacoes: ["7", "7", "7", "7", "5"])]));
        await ConferirPosicaoAsync(linha, 1, null);
        await ConferirPosicaoAsync(celula, 1, 13);
    }

    private static async Task ConferirPosicaoAsync(HttpResponseMessage resposta, int linha, int? coluna)
    {
        using JsonDocument documento = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        JsonElement item = documento.RootElement.GetProperty("errors")[0];
        item.GetProperty("field").GetString().Should().Be("arquivo");
        JsonElement posicao = item.GetProperty("posicaoNoArquivo");
        posicao.GetProperty("linha").GetInt32().Should().Be(linha);
        bool temColuna = posicao.TryGetProperty("coluna", out JsonElement valor);
        temColuna.Should().Be(coluna.HasValue);
        if (coluna.HasValue)
        {
            valor.GetInt32().Should().Be(coluna.Value);
        }
    }

    private static async Task<HttpResponseMessage> ImportarSemArquivoAsync(HttpClient client, Cenario cenario)
    {
        using MultipartFormDataContent formulario = new() { { new StringContent("INEP_ENEM_RETORNO"), "leiauteCodigo" }, { new StringContent("v1"), "leiauteVersao" } };
        using HttpRequestMessage requisicao = Requisicao(HttpMethod.Post, cenario.Base, formulario);
        return await client.SendAsync(requisicao);
    }

    private static async Task ConferirRecusaAsync(HttpResponseMessage resposta, HttpStatusCode status, string codigo)
    {
        resposta.StatusCode.Should().Be(status);
        (await CodigoAsync(resposta)).Should().Be(codigo);
    }

    [Fact(DisplayName = "com as inscrições abertas a importação é 422 e nenhum lote é criado")]
    public async Task Importar_InscricoesAbertas_NaoCriaLote()
    {
        Cenario cenario = await _apoio.NovoCenarioAsync([0], semSegundaOpcao: [], fimDasInscricoes: new DateTimeOffset(2099, 12, 20, 15, 0, 0, TimeSpan.Zero));
        using HttpClient client = _fixture.Factory.CreateClient();

        HttpResponseMessage resposta = await ImportarAsync(client, cenario, Arquivo(0));

        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await CodigoAsync(resposta)).Should().Be("uniplus.selecao.notas_do_enem.inscricoes_em_andamento");
        (await resposta.Content.ReadAsStringAsync()).Should().Contain("20/12/2099 às 12h00");
        (await QuantidadeDeLotesAsync(client, cenario)).Should().Be(0);
    }

    [Fact(DisplayName = "arquivo com BOM e fim de linha CRLF é aceito")]
    public async Task Importar_BomECrlf_Aceito()
    {
        Cenario cenario = await _apoio.NovoCenarioAsync(0, 1);
        using HttpClient client = _fixture.Factory.CreateClient();

        HttpResponseMessage resposta = await ImportarAsync(
            client, cenario, Bytes([Linha(Pessoas[0], 1), Linha(Pessoas[1], 2)], "\r\n", comBom: true));

        resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
        using JsonDocument doc = await LerAsync(resposta);
        doc.RootElement.GetProperty("totalDeInscritosAtualizados").GetInt32().Should().Be(2);
    }

    [Fact(DisplayName = "duas importações simultâneas do mesmo arquivo resultam em um só lote")]
    public async Task Importar_Concorrente_UmSoLote()
    {
        Cenario cenario = await _apoio.NovoCenarioAsync(0, 1);
        using HttpClient client = _fixture.Factory.CreateClient();
        byte[] arquivo = Bytes([Linha(Pessoas[0], 1), Linha(Pessoas[1], 2)]);

        HttpResponseMessage[] respostas = await Task.WhenAll(
            ImportarAsync(client, cenario, arquivo), ImportarAsync(client, cenario, arquivo));

        respostas.Select(r => r.StatusCode).Should().BeEquivalentTo([HttpStatusCode.Created, HttpStatusCode.OK]);
        (await QuantidadeDeLotesAsync(client, cenario)).Should().Be(1);
    }

    private sealed class ConteudoSemTamanho(byte[] bytes) : HttpContent
    {
        protected override Task SerializeToStreamAsync(Stream stream, System.Net.TransportContext? context) =>
            stream.WriteAsync(bytes).AsTask();

        protected override bool TryComputeLength(out long length)
        {
            length = 0;
            return false;
        }
    }

    [Fact(DisplayName = "413 em três tamanhos: o arquivo logo acima do limite, o dobro com Content-Length e o dobro sem Content-Length")]
    public async Task Importar_AcimaDoLimite_413EmTresTamanhos()
    {
        Cenario cenario = await _apoio.NovoCenarioAsync(0);
        using HttpClient client = _fixture.Factory.CreateClient();
        const int Limite = 10 * 1024 * 1024;

        HttpResponseMessage logoAcima = await ImportarAsync(client, cenario, new byte[Limite + 1]);
        HttpResponseMessage dobroComTamanho = await ImportarAsync(client, cenario, new byte[2 * Limite]);
        HttpResponseMessage dobroSemTamanho = await ImportarSemTamanhoAsync(client, cenario, 2 * Limite);

        await ConferirRecusaDeTamanhoAsync(logoAcima, "uniplus.selecao.notas_do_enem.arquivo_grande_demais");
        await ConferirRecusaDeTamanhoAsync(dobroComTamanho, "uniplus.requisicao.corpo_acima_do_limite");
        dobroSemTamanho.StatusCode.Should().Be(HttpStatusCode.RequestEntityTooLarge);
        (await QuantidadeDeLotesAsync(client, cenario)).Should().Be(0);
    }

    [Fact(DisplayName = "o arquivo de exatamente 10 MiB, com o enquadramento do formulário dentro da folga de 64 KiB, não é recusado pelo tamanho")]
    public async Task Importar_ArquivoNoLimiteComFolgaDoFormulario_NaoERecusadoPeloTamanho()
    {
        Cenario cenario = await _apoio.NovoCenarioAsync(0);
        using HttpClient client = _fixture.Factory.CreateClient();

        HttpResponseMessage resposta = await ImportarAsync(client, cenario, new byte[10 * 1024 * 1024]);

        resposta.StatusCode.Should().NotBe(HttpStatusCode.RequestEntityTooLarge);
    }

    [Fact(DisplayName = "o formulário de um arquivo no tamanho máximo fica só em memória")]
    public async Task Importar_ArquivoNoLimite_FicaSoEmMemoria()
    {
        Cenario cenario = await _apoio.NovoCenarioAsync(0);
        GuardaDoCorpoObservada guarda = new();
        await using WebApplicationFactory<HostAssemblyMarker> servidor = _fixture.Factory.WithWebHostBuilder(
            construtor => construtor.ConfigureTestServices(
                servicos => servicos.AcrescentarAoConjuntoDeRegistros(ServiceDescriptor.Singleton<IStartupFilter>(guarda))));
        using HttpClient client = servidor.CreateClient();

        using HttpResponseMessage resposta = await ImportarAsync(client, cenario, new byte[10 * 1024 * 1024]);

        resposta.StatusCode.Should().NotBe(HttpStatusCode.RequestEntityTooLarge);
        guarda.Guardados.Should().ContainSingle().Which.Should().Be((10L * 1024 * 1024, true));
    }

    private static async Task ConferirRecusaDeTamanhoAsync(HttpResponseMessage resposta, string codigo)
    {
        resposta.StatusCode.Should().Be(HttpStatusCode.RequestEntityTooLarge);
        resposta.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        (await CodigoAsync(resposta)).Should().Be(codigo);
    }

    private static async Task<HttpResponseMessage> ImportarSemTamanhoAsync(HttpClient client, Cenario cenario, int tamanho)
    {
        using MultipartFormDataContent formulario = Formulario(new byte[tamanho]);
        byte[] corpo = await formulario.ReadAsByteArrayAsync();
        using ConteudoSemTamanho semTamanho = new(corpo);
        semTamanho.Headers.ContentType = formulario.Headers.ContentType;
        using HttpRequestMessage requisicao = Requisicao(HttpMethod.Post, cenario.Base, semTamanho);
        requisicao.Headers.TransferEncodingChunked = true;
        return await client.SendAsync(requisicao);
    }

    [Fact(DisplayName = "inscrição que concorre a curso fora do edital divulgado recusa o lote inteiro, sem gravar nada")]
    public async Task Importar_OfertaForaDoEdital_RecusaOLote()
    {
        Cenario cenario = await _apoio.NovoCenarioAsync(0);
        await InscreverEmOfertaForaDoEditalAsync(cenario);

        using HttpClient client = _fixture.Factory.CreateClient();

        HttpResponseMessage resposta = await ImportarAsync(client, cenario, Bytes([Linha(Pessoas[0], 1), Linha(Pessoas[1], 2)]));

        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await CodigoAsync(resposta)).Should().Be("uniplus.selecao.notas_do_enem.oferta_de_inscricao_fora_do_edital");
        (await QuantidadeDeLotesAsync(client, cenario)).Should().Be(0);
    }

    private async Task InscreverEmOfertaForaDoEditalAsync(Cenario cenario)
    {
        await using AsyncServiceScope scope = _fixture.Factory.Services.CreateAsyncScope();
        await InscricoesDoEnemDeTeste.NovaInscricaoAsync(
            scope.ServiceProvider.GetRequiredService<UniPlusDbContext>(),
            scope.ServiceProvider.GetRequiredService<IUniPlusEncryptionService>(),
            scope.ServiceProvider.GetRequiredService<IUniPlusBlindIndexService>(),
            new(cenario.Processo.ProcessoId, Pessoas[1], SituacaoInscricao.Enviada, Edicao)
            {
                OfertaCursoId = cenario.Processo.OfertaTecnologicaId,
                OfertaCursoSegundaOpcaoId = Guid.CreateVersion7(),
            });
    }

    [Fact(DisplayName = "arquivo com prova ausente e nota diferente de zero é recusado e nenhum lote é criado")]
    public async Task Importar_AusenteComNota_NaoCriaLote()
    {
        Cenario cenario = await _apoio.NovoCenarioAsync(0);
        using HttpClient client = _fixture.Factory.CreateClient();

        HttpResponseMessage resposta = await ImportarAsync(client, cenario, Bytes([LinhaComMatematicaAusenteEComNota(Pessoas[0], 1)]));

        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await CodigoAsync(resposta)).Should().Be("uniplus.selecao.notas_do_enem.arquivo_fora_do_leiaute");
        (await QuantidadeDeLotesAsync(client, cenario)).Should().Be(0);
    }
}
