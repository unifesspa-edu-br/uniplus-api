namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Npgsql;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.PublicacoesComContexto;

/// <summary>Faz o banco recusar a gravação do prazo de recurso de um só processo, até ser descartada.</summary>
internal sealed class FalhaForcadaAoGravarOPrazo : IAsyncDisposable
{
    private const string Remocao =
        "DROP TRIGGER falha_do_prazo_de_teste ON selecao.prazos_de_recurso; DROP FUNCTION selecao.falha_do_prazo_de_teste();";

    private readonly IServiceProvider _servicos;

    private FalhaForcadaAoGravarOPrazo(IServiceProvider servicos)
    {
        _servicos = servicos;
    }

    internal static async Task<FalhaForcadaAoGravarOPrazo> ArmarAsync(IServiceProvider servicos, Guid processoId)
    {
        await ExecutarAsync(servicos, $"""
            CREATE FUNCTION selecao.falha_do_prazo_de_teste() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN
                RAISE EXCEPTION 'falha forçada ao gravar o prazo de recurso';
            END $$;
            CREATE TRIGGER falha_do_prazo_de_teste BEFORE INSERT ON selecao.prazos_de_recurso
                FOR EACH ROW WHEN (NEW.processo_seletivo_id = '{processoId}') EXECUTE FUNCTION selecao.falha_do_prazo_de_teste();
            """);

        return new(servicos);
    }

    public async ValueTask DisposeAsync() => await ExecutarAsync(_servicos, Remocao);

    private static async Task ExecutarAsync(IServiceProvider servicos, string comando)
    {
        await using AsyncServiceScope escopo = servicos.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        await banco.Database.OpenConnectionAsync();
        await CenarioDasPublicacoesComContexto.ExecutarAsync((NpgsqlConnection)banco.Database.GetDbConnection(), comando);
    }
}
