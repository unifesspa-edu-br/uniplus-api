namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.PublicacaoPeloEndpointDeTeste;

/// <summary>O processo já publicado e o corpo da retificação pelo endpoint, que os testes do envio único compartilham.</summary>
internal static class RetificacaoDeProcessoPublicadoDeTeste
{
    /// <summary>Semeia o processo, publica a versão 1 pelo endpoint e devolve o cliente, o processo e o documento do edital da retificação.</summary>
    internal static async Task<(HttpClient Client, Guid ProcessoId, Guid DocumentoDaRetificacao)> PublicadoAsync(CascadingFixture fixture, string nome)
    {
        ArgumentNullException.ThrowIfNull(fixture);
        await TiposDeAtoSeeder.SemearAsync(fixture.Factory.Services);

        return await PublicarOProcessoSemeadoAsync(fixture.Factory, await SemearProcessoAsync(fixture.Factory, nome));
    }

    /// <summary>O mesmo que <see cref="PublicadoAsync"/>, com etapa de nota do ENEM e a regra de homologação que confirma o retorno do INEP.</summary>
    internal static async Task<(HttpClient Client, Guid ProcessoId, Guid DocumentoDaRetificacao)> PublicadoComNotaDoEnemAsync(CascadingFixture fixture, string nome)
    {
        ArgumentNullException.ThrowIfNull(fixture);
        await TiposDeAtoSeeder.SemearAsync(fixture.Factory.Services);

        return await PublicarOProcessoSemeadoAsync(fixture.Factory, await SemearProcessoComNotaDoEnemAsync(fixture.Factory, nome));
    }

    private static async Task<(HttpClient Client, Guid ProcessoId, Guid DocumentoDaRetificacao)> PublicarOProcessoSemeadoAsync(
        CascadingApiFactory api, (Guid ProcessoId, Guid DocumentoDaAbertura) semeado)
    {
        HttpClient client = api.CreateClient();
        using HttpResponseMessage publicacao = await PublicarAsync(client, semeado.ProcessoId, semeado.DocumentoDaAbertura);
        publicacao.StatusCode.Should().Be(HttpStatusCode.NoContent, await publicacao.Content.ReadAsStringAsync());

        return (client, semeado.ProcessoId, await SemearDocumentoConfirmadoAsync(api, semeado.ProcessoId));
    }

    /// <summary>
    /// Espera a publicação do processo terminar de entregar o evento e de copiar os documentos do ato da abertura, para que o
    /// estado lido antes da retificação já conte as mensagens que a publicação deixou e não as veja chegar depois.
    /// </summary>
    internal static async Task AguardarAPublicacaoAssentadaAsync(CascadingFixture fixture, Guid processoId)
    {
        ArgumentNullException.ThrowIfNull(fixture);
        Guid atoDaAbertura = await ObterAtoIdAsync(fixture.Factory, processoId);
        await EstadoDaRetificacaoNoBanco.MensagensPendentesAssentadasAsync(fixture.Factory.Services, processoId, atoDaAbertura);
    }

    /// <summary>O corpo da retificação sem o documento da configuração, que cada teste acrescenta.</summary>
    internal static JsonObject CorpoDa(Guid documento, DateOnly? dataDoAto = null) => JsonSerializer.SerializeToNode(new
    {
        motivo = "Correção do prazo de inscrição",
        numero = "001/2026-R1",
        documentoEditalId = documento,
        ato = new
        {
            orgao = "CEPS",
            serie = "EDITAL",
            ano = 2026,
            dataDoAto = (dataDoAto ?? DateOnly.FromDateTime(DateTime.UtcNow)).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            assinante = "Diretor do CEPS",
            tipoAtoCodigo = DadosDoAtoDeTeste.TipoRetificacao,
        },
    })!.AsObject();

    internal static Task<HttpResponseMessage> EnviarComAConfiguracaoAsync(HttpClient client, Guid processoId, Guid documento, JsonObject configuracao, DateOnly? dataDoAto = null)
    {
        JsonObject corpo = CorpoDa(documento, dataDoAto);
        corpo["configuracao"] = configuracao;

        return EnvioUnicoDaRetificacaoDeTeste.EnviarAsync(client, processoId, corpo);
    }

    /// <summary>O documento lido na versão vigente, com o fim da primeira fase mudado pelo número de dias dado.</summary>
    internal static async Task<(JsonObject Configuracao, string ETag, DateTimeOffset FimAntes, DateTimeOffset FimNovo)> ComOFimDaPrimeiraFaseMudadoAsync(
        HttpClient client, Guid processoId, int dias)
    {
        (JsonObject configuracao, string etag) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(client, processoId);
        DateTimeOffset antes = MudarOFimDaPrimeiraFase(configuracao, dias);

        return (configuracao, etag, antes, antes.AddDays(dias));
    }

    /// <summary>Muda o fim da primeira fase do documento e devolve o fim que ela tinha.</summary>
    internal static DateTimeOffset MudarOFimDaPrimeiraFase(JsonObject configuracao, int dias)
    {
        ArgumentNullException.ThrowIfNull(configuracao);
        JsonNode fase = configuracao["cronograma"]!["fases"]![0]!;
        return MudarOFimDaFase(fase, dias);
    }

    /// <summary>Muda o fim da fase identificada pela chave e devolve o fim que ela tinha.</summary>
    internal static DateTimeOffset MudarOFimDaFase(JsonObject configuracao, string chave, int dias)
    {
        ArgumentNullException.ThrowIfNull(configuracao);
        JsonNode fase = configuracao["cronograma"]!["fases"]!.AsArray().Single(item => item!["chave"]!.GetValue<string>() == chave)!;
        return MudarOFimDaFase(fase, dias);
    }

    private static DateTimeOffset MudarOFimDaFase(JsonNode fase, int dias)
    {
        DateTimeOffset antes = fase["fim"]!.GetValue<DateTimeOffset>();
        fase["fim"] = antes.AddDays(dias).ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss.ffffff'Z'", CultureInfo.InvariantCulture);

        return antes;
    }

    internal static async Task<int> VersoesAsync(CascadingFixture fixture, Guid processoId)
    {
        ArgumentNullException.ThrowIfNull(fixture);
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();

        return await db.VersoesConfiguracao.AsNoTracking().CountAsync(v => v.ProcessoSeletivoId == processoId);
    }

    /// <summary>As versões do processo em ordem de número.</summary>
    internal static async Task<List<VersaoConfiguracao>> VersoesEmOrdemAsync(CascadingFixture fixture, Guid processoId)
    {
        ArgumentNullException.ThrowIfNull(fixture);
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();

        return await db.VersoesConfiguracao.AsNoTracking()
            .Where(v => v.ProcessoSeletivoId == processoId).OrderBy(v => v.NumeroVersao).ToListAsync();
    }
}
