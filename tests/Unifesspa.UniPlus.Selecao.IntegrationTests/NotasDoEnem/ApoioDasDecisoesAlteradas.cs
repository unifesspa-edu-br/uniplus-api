namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

using Npgsql;

using Outbox.Cascading;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Events;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDaImportacaoDeNotasDeTeste;

internal static class ApoioDasDecisoesAlteradas
{
    internal static async Task<DecisaoDeRecursoSobreNotaEvent> CriarAsync(CascadingFixture fixture,
        WebApplicationFactory<HostAssemblyMarker> host, Cenario cenario, int pessoa)
    {
        NotaInformadaNaProposta[] notas = [.. AreaDoEnem.Todas.Select(area =>
            new NotaInformadaNaProposta(ProcessoDoEnemPublicadoDeTeste.Edicao, area, 900m, SituacaoDaProvaNoEnem.Presente))];
        JulgamentoDeRecurso julgamento = await DecisaoDeRecursoSobreNotaDeTeste.MontarAsync(
            fixture, host, cenario, cenario.Inscricoes[pessoa], notas, SentidoDoMotivo.Favoravel);
        await using AsyncServiceScope escopo = host.Services.CreateAsyncScope();
        return await DecisaoDeRecursoSobreNotaDeTeste.GravarAsync(escopo.ServiceProvider, julgamento);
    }

    internal static Task MudarDataAsync(CascadingFixture fixture, Guid decisao, DateTimeOffset data) =>
        AlterarAsync(fixture, decisao, "UPDATE selecao.decisoes_de_recurso SET decidida_em = @data WHERE id = @id", data);

    internal static Task EstragarPropostaAsync(CascadingFixture fixture, Guid decisao) => AlterarAsync(fixture, decisao,
        "UPDATE selecao.propostas_do_julgamento SET resultado_cifrado = set_byte(resultado_cifrado, length(resultado_cifrado) / 2, get_byte(resultado_cifrado, length(resultado_cifrado) / 2) # 1) WHERE id = (SELECT proposta_id FROM selecao.decisoes_de_recurso WHERE id = @id)", null);

    private static async Task AlterarAsync(CascadingFixture fixture, Guid decisao, string sql, DateTimeOffset? data)
    {
        await using NpgsqlConnection conexao = new(fixture.ConnectionString);
        await conexao.OpenAsync();
        await using NpgsqlTransaction transacao = await conexao.BeginTransactionAsync();
        await using NpgsqlCommand permissao = new("SET LOCAL session_replication_role = replica", conexao, transacao);
        await permissao.ExecuteNonQueryAsync();
        await using NpgsqlCommand comando = new(sql, conexao, transacao);
        comando.Parameters.AddWithValue("id", decisao);
        if (data.HasValue) comando.Parameters.AddWithValue("data", data.Value);
        (await comando.ExecuteNonQueryAsync()).Should().Be(1);
        await transacao.CommitAsync();
    }
}
