namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;

/// <summary>
/// A origem que os testes de persistência dão ao envio ao INEP: o banco exige uma versão da configuração e uma banca que
/// existam, e o tipo da fase não tem chave estrangeira.
/// </summary>
internal static class OrigemDoEnvioDeTeste
{
    /// <summary>Grava uma banca de fase do processo e devolve a origem com ela e a versão dada.</summary>
    public static async Task<OrigemDoAtoDaBanca> NovaAsync(UniPlusDbContext contexto, Guid processoId, Guid versaoId)
    {
        ArgumentNullException.ThrowIfNull(contexto);

        Guid banca = Guid.CreateVersion7();
        string chave = $"banca_{banca:N}";
        await contexto.Database.ExecuteSqlInterpolatedAsync(
            $"INSERT INTO selecao.bancas (id, processo_seletivo_id, chave_local, lugar, filtro_de_modalidades_declarado) VALUES ({banca}, {processoId}, {chave}, 'FASE', false)");
        return new(Guid.CreateVersion7(), versaoId, banca);
    }

    /// <summary>Grava uma banca de fase do processo e devolve a origem com ela e uma versão da configuração que o processo já tem.</summary>
    public static async Task<OrigemDoAtoDaBanca> DoProcessoAsync(UniPlusDbContext contexto, Guid processoId)
    {
        ArgumentNullException.ThrowIfNull(contexto);

        Guid versao = await contexto.VersoesConfiguracao.Where(v => v.ProcessoSeletivoId == processoId).Select(v => v.Id).FirstAsync();
        return await NovaAsync(contexto, processoId, versao);
    }
}
