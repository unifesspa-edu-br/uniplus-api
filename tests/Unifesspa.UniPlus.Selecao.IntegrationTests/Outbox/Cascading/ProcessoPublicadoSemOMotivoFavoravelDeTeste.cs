namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.PublicacaoPeloEndpointDeTeste;

internal static class ProcessoPublicadoSemOMotivoFavoravelDeTeste
{
    internal static async Task<(HttpClient, Guid, Guid)> PublicadoAntigoAsync(CascadingFixture fixture, bool semTipoDeDecisao = false)
    {
        CascadingApiFactory api = fixture.Factory;
        await TiposDeAtoSeeder.SemearAsync(api.Services);
        DateTimeOffset inicio = DateTimeOffset.UtcNow.AddDays(30);
        await using AsyncServiceScope escopo = api.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        (ProcessoSeletivo processo, DocumentoAPublicar abertura) = await ProcessoSeletivoPublicavelSeeder.SemearAsync(db,
            new OpcoesDoProcessoSeletivoPublicavel { Nome = $"Processo {Guid.CreateVersion7()}", InicioDaFaseDeResultado = inicio, FimDasInscricoes = inicio.AddDays(5) });
        HttpClient cliente = api.CreateClient();
        using HttpResponseMessage resposta = await PublicacaoPeloEndpointDeTeste.PublicarAsync(cliente, processo.Id, abertura.Id);
        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
        await ReconstituirPublicacaoAntigaAsync(db, processo.Id, semTipoDeDecisao);
        return (cliente, processo.Id, await SemearDocumentoConfirmadoAsync(api, processo.Id));
    }

    private static async Task ReconstituirPublicacaoAntigaAsync(UniPlusDbContext db, Guid processo, bool semTipoDeDecisao)
    {
        VersaoConfiguracao versao = await db.VersoesConfiguracao.SingleAsync(v => v.ProcessoSeletivoId == processo);
        JsonObject envelope = JsonNode.Parse(versao.ConfiguracaoCongelada)!.AsObject();
        JsonArray motivos = envelope["motivosDeDecisao"]!.AsArray();
        motivos.Remove(motivos.Single(m => m!["codigo"]!.GetValue<string>() == MotivosDaHomologacaoDeTeste.CodigoFavoravel));
        if (semTipoDeDecisao)
        {
            envelope["cronogramaFases"]!["fases"]!.AsArray().Single(f => f!["chave"]!.GetValue<string>() == "fase_resultado_final")!["tiposDeDecisao"] = new JsonArray();
        }
        byte[] bytes = PerfilCanonicoV1.Instancia.Serializar(ContextoDosRotulos.SemContexto(envelope).AsObject());
        DocumentoCongelado congelado = new(bytes, versao.SchemaVersion, versao.AlgoritmoHash, versao.AtoCriadorHash);
        VersaoConfiguracao antiga = VersaoConfiguracao.Abrir(processo, congelado, versao.AtoCriadorId, versao.AtorUsuarioContaId, versao.VigenteAPartirDe);
        await GravarPublicacaoAntigaAsync(db, processo, versao, antiga);
    }

    private static async Task GravarPublicacaoAntigaAsync(UniPlusDbContext db, Guid processo, VersaoConfiguracao versao, VersaoConfiguracao antiga)
    {
        await using IDbContextTransaction transacao = await db.Database.BeginTransactionAsync();
        await db.Database.ExecuteSqlRawAsync("SET LOCAL session_replication_role = replica");
        await db.Database.ExecuteSqlRawAsync("UPDATE selecao.versoes_configuracao SET bytes_da_configuracao = {0}, conteudo_da_configuracao = CAST({1} AS jsonb), hash_configuracao = {2} WHERE id = {3}", antiga.ConfiguracaoCongeladaCanonica, antiga.ConfiguracaoCongelada, antiga.HashConfiguracao, versao.Id);
        List<MotivoDeDecisaoDoProcesso> escolhidos = await db.MotivosDeDecisaoDoProcesso.Where(m => m.ProcessoSeletivoId == processo).ToListAsync();
        db.MotivosDeDecisaoDoProcesso.Remove(escolhidos.Single(m => m.Codigo.Valor == MotivosDaHomologacaoDeTeste.CodigoFavoravel));
        await db.SaveChangesAsync();
        await transacao.CommitAsync();
    }
}
