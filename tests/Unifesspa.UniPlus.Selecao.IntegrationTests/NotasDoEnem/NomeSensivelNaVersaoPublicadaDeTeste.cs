namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;

using Outbox.Cascading;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;

/// <summary>Um processo cuja versão publicada classificou o nome da pessoa como dado sensível, com a base legal que já tinha.</summary>
internal static class NomeSensivelNaVersaoPublicadaDeTeste
{
    // A versão publicada não muda por nenhuma rota: o teste a regrava no banco, com o documento e o resumo coerentes entre si.
    private const string Regravacao = """
        UPDATE selecao.versoes_configuracao
        SET bytes_da_configuracao = {0}, conteudo_da_configuracao = CAST({1} AS jsonb), hash_configuracao = {2}
        WHERE id = {3}
        """;

    internal static async Task ClassificarAsync(CascadingFixture fixture, Guid processo)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        VersaoConfiguracao publicada = await db.VersoesConfiguracao.AsNoTracking().SingleAsync(versao => versao.ProcessoSeletivoId == processo);
        VersaoConfiguracao comNomeSensivel = ComNomeSensivel(publicada);
        Result<EnvelopeReidratado> leitura = escopo.ServiceProvider.GetRequiredService<IRegistroCodecsEnvelope>().Reidratar(comNomeSensivel);
        leitura.IsSuccess.Should().BeTrue(leitura.Error?.Message);
        await using IDbContextTransaction transacao = await db.Database.BeginTransactionAsync();
        await db.Database.ExecuteSqlRawAsync("SET LOCAL session_replication_role = replica");
        int alteradas = await db.Database.ExecuteSqlRawAsync(
            Regravacao, comNomeSensivel.ConfiguracaoCongeladaCanonica, comNomeSensivel.ConfiguracaoCongelada, comNomeSensivel.HashConfiguracao, publicada.Id);
        alteradas.Should().Be(1);
        await transacao.CommitAsync();
    }

    private static VersaoConfiguracao ComNomeSensivel(VersaoConfiguracao publicada)
    {
        JsonObject documento = JsonNode.Parse(publicada.ConfiguracaoCongelada)!.AsObject();
        JsonNode[] nomes = [.. documento["dadosDosFormularios"]!.AsArray().OfType<JsonNode>()
            .Where(static dado => PreferenciaDoNome.CodigosDosNomes.Contains(dado["codigoDoDado"]!.GetValue<string>()))];
        nomes.Should().NotBeEmpty("a versão precisa pedir o nome para classificá-lo");
        foreach (JsonNode nome in nomes) nome["classificacaoProtecao"] = "SENSIVEL";
        byte[] bytes = PerfilCanonicoV1.Instancia.Serializar(ContextoDosRotulos.SemContexto(documento).AsObject());
        return VersaoConfiguracao.Abrir(publicada.ProcessoSeletivoId, new(bytes, publicada.SchemaVersion, publicada.AlgoritmoHash, publicada.AtoCriadorHash),
            publicada.AtoCriadorId, publicada.AtorUsuarioContaId, publicada.VigenteAPartirDe);
    }
}
