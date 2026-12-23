namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static DocumentosDaConvocacaoPelaBordaDeTeste;
using static ProcessoComHabilitacaoDeTeste;

/// <summary>
/// A leitura pela borda do comprovante do formulário de uma convocação, e o que o resumo do formulário diz do que já se
/// enviou. Pessoas fictícias.
/// </summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class ComprovanteDaConvocacaoEndpointTests(CascadingFixture fixture)
{
    private const string NaoEncontrado = "uniplus.selecao.inscricao.comprovante_nao_encontrado";

    [Fact(DisplayName = "Cada envio tem o próprio comprovante, com o que foi enviado nele, e o último é o que vale")]
    public async Task Obter_DoisEnvios_CadaUmComOSeu()
    {
        await using CandidataInscritaDeTeste candidata = await InscreverAsync(nameof(Obter_DoisEnvios_CadaUmComOSeu));
        Guid convocacao = await ConvocarComRgAsync(candidata);
        await EnviarAceitoAsync(candidata, convocacao, await ETagAsync(candidata, convocacao));
        await AnexarVerificadoAsync(candidata, convocacao, DocumentoDeTodos);
        (await ResumosAsync(candidata, convocacao)).Should().Equal((1, true), (1, true));

        await EnviarAceitoAsync(candidata, convocacao, await ETagAsync(candidata, convocacao));

        (await ResumosAsync(candidata, convocacao)).Should().Equal((2, false), (2, false));
        ConferirPosicao(await ComprovanteAsync(candidata, convocacao, 1), convocacao, (1, false, null, 2), arquivosDoRg: 1);
        ConferirPosicao(await ComprovanteAsync(candidata, convocacao, 2), convocacao, (2, true, 1, null), arquivosDoRg: 2);
    }

    [Fact(DisplayName = "O número que não foi emitido responde como não encontrado, e o formulário nunca enviado não tem número")]
    public async Task Obter_NumeroNaoEmitido_NaoEncontrado()
    {
        await using CandidataInscritaDeTeste candidata = await InscreverAsync(nameof(Obter_NumeroNaoEmitido_NaoEncontrado));
        Guid convocacao = await ConvocarComRgAsync(candidata);
        (await ResumosAsync(candidata, convocacao)).Should().Equal((null, false), (null, false));
        await ConferirRecusasAsync(candidata.ComprovanteAsync(convocacao, Habilitacao, 1), HttpStatusCode.NotFound, (null, NaoEncontrado));

        await EnviarAceitoAsync(candidata, convocacao, await ETagAsync(candidata, convocacao));

        await ConferirRecusasAsync(candidata.ComprovanteAsync(convocacao, Habilitacao, 0), HttpStatusCode.NotFound, (null, NaoEncontrado));
        await ConferirRecusasAsync(candidata.ComprovanteAsync(convocacao, Habilitacao, 2), HttpStatusCode.NotFound, (null, NaoEncontrado));
    }

    [Fact(DisplayName = "A convocação de outra inscrição responde como não encontrada")]
    public async Task Obter_ConvocacaoDeOutraInscricao_NaoEncontrada()
    {
        await using CandidataInscritaDeTeste candidata = await InscreverAsync(nameof(Obter_ConvocacaoDeOutraInscricao_NaoEncontrada));
        Guid deOutra = (await candidata.ConvocarAsync("AC", candidata.InscricaoId, Guid.CreateVersion7()))[1];

        await ConferirRecusasAsync(candidata.ComprovanteAsync(deOutra, Habilitacao, 1), HttpStatusCode.NotFound,
            (null, "uniplus.selecao.preenchimento_da_convocacao.convocacao_nao_encontrada"));
    }

    private static async Task<JsonElement> ComprovanteAsync(CandidataInscritaDeTeste candidata, Guid convocacao, int numero)
    {
        using HttpResponseMessage lido = await candidata.ComprovanteAsync(convocacao, Habilitacao, numero);
        JsonElement corpo = await lido.Content.ReadFromJsonAsync<JsonElement>();
        lido.StatusCode.Should().Be(HttpStatusCode.OK, corpo.ToString());
        lido.Headers.CacheControl!.NoStore.Should().BeTrue();
        return corpo;
    }

    private static void ConferirPosicao(
        JsonElement comprovante, Guid convocacao, (int Numero, bool Vale, int? Anterior, int? Seguinte) posicao, int arquivosDoRg)
    {
        ConferirTitularEConvocacao(comprovante, convocacao);
        JsonElement inscricao = comprovante.GetProperty("inscricao");
        (inscricao.GetProperty("numero").GetInt32(), inscricao.GetProperty("vale").GetBoolean(),
            Numero(inscricao, "numeroAnterior"), Numero(inscricao, "numeroSeguinte")).Should().Be(posicao);
        comprovante.GetProperty("formulario").GetProperty("documentos").EnumerateArray()
            .Single(static d => d.GetProperty("nome").GetString() == $"Documento {DocumentoDeTodos}")
            .GetProperty("arquivos").GetArrayLength().Should().Be(arquivosDoRg);
    }

    private static void ConferirTitularEConvocacao(JsonElement comprovante, Guid convocacao)
    {
        JsonElement titular = comprovante.GetProperty("candidato");
        titular.GetProperty("nomeCivil").GetString().Should().Be(PersonasDeTeste.NomeFernandaDrumond);
        titular.GetProperty("cpfCompleto").GetString().Should().Be(PersonasDeTeste.FernandaDrumond.Valor);
        JsonElement daConvocacao = comprovante.GetProperty("convocacao");
        daConvocacao.GetProperty("convocacaoId").GetGuid().Should().Be(convocacao);
        daConvocacao.GetProperty("faseChave").GetString().Should().Be(FaseDaChamada);
        daConvocacao.GetProperty("modalidadeCodigo").GetString().Should().Be("AC");
    }

    // O resumo da lista e o da abertura dizem a mesma coisa.
    private static async Task<(int? Numero, bool Alteracao)[]> ResumosAsync(CandidataInscritaDeTeste candidata, Guid convocacao)
    {
        using HttpResponseMessage listadas = await candidata.ListarAsync();
        JsonElement lista = await listadas.Content.ReadFromJsonAsync<JsonElement>();
        listadas.StatusCode.Should().Be(HttpStatusCode.OK, lista.ToString());
        JsonElement daLista = lista.EnumerateArray().Single(c => c.GetProperty("id").GetGuid() == convocacao)
            .GetProperty("formularios")[0];
        JsonElement daAbertura = (await AbrirAsync(candidata, convocacao)).GetProperty("resumo");
        return [Resumo(daLista), Resumo(daAbertura)];
    }

    private static (int?, bool) Resumo(JsonElement formulario) =>
        (Numero(formulario, "numeroDoUltimoComprovante"), formulario.GetProperty("alteracaoNaoEnviada").GetBoolean());

    private static int? Numero(JsonElement objeto, string campo) =>
        objeto.TryGetProperty(campo, out JsonElement valor) && valor.ValueKind == JsonValueKind.Number ? valor.GetInt32() : null;

    // Na ampla concorrência o formulário só exige o RG.
    private static async Task<Guid> ConvocarComRgAsync(CandidataInscritaDeTeste candidata)
    {
        Guid convocacao = (await candidata.ConvocarAsync("AC", candidata.InscricaoId))[0];
        await AnexarVerificadoAsync(candidata, convocacao, DocumentoDeTodos);
        return convocacao;
    }

    private Task<CandidataInscritaDeTeste> InscreverAsync(string nomeDoProcesso) =>
        CandidataInscritaDeTeste.CriarAsync(fixture, nomeDoProcesso);
}
