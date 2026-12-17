namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;

/// <summary>
/// A origem que os testes de persistência dão ao envio ao INEP: o banco exige uma versão da configuração e uma banca que
/// existam, e o tipo da fase não tem chave estrangeira. A banca vem da fase que o próprio processo declara, porque o banco
/// só aceita a identidade de uma banca junto da sua declaração.
/// </summary>
internal static class OrigemDoEnvioDeTeste
{
    /// <summary>Devolve a origem com a banca de fase que o processo declara e a versão dada.</summary>
    public static async Task<OrigemDoAtoDaBanca> NovaAsync(UniPlusDbContext contexto, Guid processoId, Guid versaoId)
    {
        ArgumentNullException.ThrowIfNull(contexto);

        Guid banca = await contexto.ProcessosSeletivos
            .Where(p => p.Id == processoId)
            .SelectMany(p => p.IdentidadesDasBancas)
            .Where(b => b.Lugar == LugarDaBanca.Fase && b.RetiradaNaVersao == null)
            .OrderBy(b => b.Id)
            .Select(b => b.Id)
            .FirstAsync();
        return new(Guid.CreateVersion7(), versaoId, banca);
    }

    /// <summary>Devolve a origem com a banca de fase que o processo declara e uma versão da configuração que o processo já tem.</summary>
    public static async Task<OrigemDoAtoDaBanca> DoProcessoAsync(UniPlusDbContext contexto, Guid processoId)
    {
        ArgumentNullException.ThrowIfNull(contexto);

        Guid versao = await contexto.VersoesConfiguracao.Where(v => v.ProcessoSeletivoId == processoId).Select(v => v.Id).FirstAsync();
        return await NovaAsync(contexto, processoId, versao);
    }
}
