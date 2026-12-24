namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Npgsql;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.PublicacoesComContexto;

/// <summary>
/// Um processo cujo preliminar da fase foi publicado pelo endpoint e ligado, direto no banco, a um cálculo da classificação: o item
/// deste cenário não divulga a classificação, então a publicação dele não faz essa ligação.
/// </summary>
internal sealed class ItemPublicadoComCalculo
{
    private const string RemocaoDaFalha =
        "DROP TRIGGER falha_da_ligacao_de_teste ON selecao.publicacoes_do_calculo; DROP FUNCTION selecao.falha_da_ligacao_de_teste();";

    private ItemPublicadoComCalculo(ProcessoComResultadosPreliminares processo, Guid original, Guid calculo)
    {
        Processo = processo;
        Original = original;
        Calculo = calculo;
    }

    internal ProcessoComResultadosPreliminares Processo { get; }

    internal Guid Original { get; }

    internal Guid Calculo { get; }

    internal static async Task<ItemPublicadoComCalculo> CriarAsync(CascadingFixture fixture, string nome)
    {
        ProcessoComResultadosPreliminares processo = await ProcessoComResultadosPreliminares.PublicadoAsync(fixture, nome);
        ItemPublicadoComCalculo cenario = new(processo, await processo.PublicarOItemAsync(processo.Itens.PreliminarDaFase), Guid.CreateVersion7());
        await cenario.LigarAoCalculoAsync();

        return cenario;
    }

    /// <summary>Envia pelo endpoint a correção do ato dado, com documento próprio.</summary>
    internal async Task<HttpResponseMessage> CorrigirAsync(Guid ato) =>
        await CorrigirAsync(ato, await Processo.DocumentoDoItemAsync());

    internal Task<HttpResponseMessage> CorrigirAsync(Guid ato, Guid documento) =>
        PublicarProdutoDoEditalEndpointTests.PublicarAsync(
            Processo.Client, Processo.ProcessoId, Processo.Itens.PreliminarDaFase, documento,
            new PublicarProdutoDoEditalEndpointTests.OpcoesDaPublicacao(AtoCorrigidoId: ato, Motivo: "Erro de digitação"));

    internal Task<IReadOnlyDictionary<Guid, Guid>> CalculosPorAtoAsync() => CalculosPorAtoAsync(Processo);

    /// <summary>O cálculo que cada ato do processo publicou.</summary>
    internal static async Task<IReadOnlyDictionary<Guid, Guid>> CalculosPorAtoAsync(ProcessoComResultadosPreliminares processo)
    {
        await using AsyncServiceScope escopo = processo.Api.Services.CreateAsyncScope();

        return await escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>().PublicacoesDoCalculo.AsNoTracking()
            .Where(publicacao => publicacao.ProcessoSeletivoId == processo.ProcessoId)
            .ToDictionaryAsync(static publicacao => publicacao.AtoDoProcessoId, static publicacao => publicacao.CalculoId);
    }

    internal async Task<int> ContarCorrecoesAsync()
    {
        await using AsyncServiceScope escopo = Processo.Api.Services.CreateAsyncScope();

        return await escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>().AtosDoProcesso.AsNoTracking()
            .CountAsync(ato => ato.ProcessoSeletivoId == Processo.ProcessoId && ato.AtoCorrigidoId != null);
    }

    /// <summary>Faz o banco recusar a gravação da ligação deste processo enquanto a ação corre.</summary>
    internal async Task ComFalhaAoGravarALigacaoAsync(Func<Task> acao)
    {
        await ExecutarAsync(CriacaoDaFalha());
        try
        {
            await acao();
        }
        finally
        {
            await ExecutarAsync(RemocaoDaFalha);
        }
    }

    private string CriacaoDaFalha() => $"""
        CREATE FUNCTION selecao.falha_da_ligacao_de_teste() RETURNS trigger LANGUAGE plpgsql AS $$
        BEGIN
            RAISE EXCEPTION 'falha forçada ao gravar o cálculo publicado';
        END $$;
        CREATE TRIGGER falha_da_ligacao_de_teste BEFORE INSERT ON selecao.publicacoes_do_calculo
            FOR EACH ROW WHEN (NEW.processo_seletivo_id = '{Processo.ProcessoId}') EXECUTE FUNCTION selecao.falha_da_ligacao_de_teste();
        """;

    private async Task LigarAoCalculoAsync()
    {
        await using AsyncServiceScope escopo = Processo.Api.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        AtoDoProcesso ato = await banco.AtosDoProcesso.AsNoTracking().SingleAsync(a => a.Id == Original);
        Guid versao = await banco.VersoesConfiguracao.AsNoTracking().Where(v => v.ProcessoSeletivoId == Processo.ProcessoId).Select(v => v.Id).SingleAsync();
        await ExecutarAsync(CenarioDaPublicacaoDoCalculo.InserirCalculo(Calculo, Processo.ProcessoId, versao, ato.ItemDoEdital!));

        banco.PublicacoesDoCalculo.Add(PublicacaoDoCalculo.Registrar(
            ato, Calculo, OcorrenciaDoItemDoEdital.Criar(Processo.ProcessoId, ato.ItemDoEdital!, ato.CicloDoItem!.Value)));
        await banco.SaveChangesAsync();
    }

    private async Task ExecutarAsync(string comando)
    {
        await using AsyncServiceScope escopo = Processo.Api.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        await banco.Database.OpenConnectionAsync();
        await CenarioDasPublicacoesComContexto.ExecutarAsync((NpgsqlConnection)banco.Database.GetDbConnection(), comando);
    }
}
