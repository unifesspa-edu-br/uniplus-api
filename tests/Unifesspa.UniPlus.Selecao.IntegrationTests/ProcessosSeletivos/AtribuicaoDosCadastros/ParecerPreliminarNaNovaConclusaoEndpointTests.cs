namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros.PreAnalisePelaRotaDeTeste;

/// <summary>O parecer preliminar que a pessoa lê quando a pré-análise é reaberta e concluída de novo. Pessoas fictícias.</summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class ParecerPreliminarNaNovaConclusaoEndpointTests(CascadingFixture fixture)
{
    [Fact]
    public async Task Concluir_DeNovoComOutroParecer_APessoaVeONovoEAsConclusoesFicamGuardadas()
    {
        await using ConvocadaNaPreAnaliseDeTeste caso = await ConvocadaNaPreAnaliseDeTeste.CriarAsync(
            fixture, nameof(Concluir_DeNovoComOutroParecer_APessoaVeONovoEAsConclusoesFicamGuardadas));
        await PrepararAsync(caso);
        Guid motivo = await IncluirMotivoAsync(caso);
        (string primeiro, string segundo) = await ConcluirComPareceresAsync(caso, motivo);
        await ConcluirAsync(caso, null);
        await ConferirParecerAsync(caso, null);
        await ConferirConclusoesAsync(caso, primeiro, segundo);
    }

    private static async Task<(string Primeiro, string Segundo)> ConcluirComPareceresAsync(ConvocadaNaPreAnaliseDeTeste caso, Guid motivo)
    {
        string primeiro = await ConcluirELerRegistroAsync(caso, new { motivoId = motivo, texto = "Primeiro parecer." });
        await ConferirParecerAsync(caso, "Primeiro parecer.");
        await ReenviarEReabrirAsync(caso);
        string segundo = await ConcluirELerRegistroAsync(caso, new { motivoId = motivo, texto = "Segundo parecer." });
        await ConferirParecerAsync(caso, "Segundo parecer.");
        await ReenviarEReabrirAsync(caso);
        return (primeiro, segundo);
    }

    private static async Task<string> ConcluirELerRegistroAsync(ConvocadaNaPreAnaliseDeTeste caso, object parecer)
    {
        await ConcluirAsync(caso, parecer);
        return (await LerConclusoesAsync(caso))[^1];
    }

    private static async Task ConcluirAsync(ConvocadaNaPreAnaliseDeTeste caso, object? parecer)
    {
        (JsonElement aberto, string etag) = await LerCadastroAsync(caso);
        using HttpResponseMessage resposta = await PedirAsync(caso, HttpMethod.Post, "/conclusoes", Conclusao(aberto, [], parecer), etag);
        JsonElement corpo = await resposta.Content.ReadFromJsonAsync<JsonElement>();
        resposta.StatusCode.Should().Be(HttpStatusCode.Created, corpo.ToString());
        caso.Candidata.IrPara(corpo.GetProperty("registradoEm").GetDateTimeOffset().AddMinutes(1));
    }

    private static async Task ConferirParecerAsync(ConvocadaNaPreAnaliseDeTeste caso, string? texto)
    {
        using HttpResponseMessage resposta = await caso.Candidata.PedidosDeReenvioAsync(caso.ConvocacaoId);
        JsonElement corpo = await resposta.Content.ReadFromJsonAsync<JsonElement>();
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, corpo.ToString());
        string?[] textos = corpo.GetProperty("pareceresPreliminares").EnumerateArray()
            .Select(static parecer => parecer.GetProperty("texto").GetString()).ToArray();
        if (texto is null) textos.Should().BeEmpty();
        else textos.Should().Equal(texto);
    }

    private static async Task ConferirConclusoesAsync(ConvocadaNaPreAnaliseDeTeste caso, string primeiro, string segundo)
    {
        string[] conclusoes = await LerConclusoesAsync(caso);
        conclusoes.Should().HaveCount(3);
        conclusoes[..2].Should().Equal(primeiro, segundo);
    }

    // O registro inteiro, com o conteúdo cifrado, como está no banco.
    private static Task<string[]> LerConclusoesAsync(ConvocadaNaPreAnaliseDeTeste caso) =>
        caso.Candidata.ConsultarAsync(banco => banco.Database.SqlQuery<string>($"""
            SELECT to_jsonb(conclusao)::text AS "Value" FROM selecao.conclusoes_da_pre_analise conclusao
            WHERE avaliacao_id = {caso.Convocado.Cadastro} ORDER BY numero
            """).ToArrayAsync());
}
