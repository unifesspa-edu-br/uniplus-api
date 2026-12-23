namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;

/// <summary>
/// As linhas de formulários respondidos para convocações. Respostas, endereços e pessoas valem para a inscrição, então
/// vêm de qualquer convocação que já os tenha guardado; os aceites são só os da convocação pedida.
/// </summary>
internal static class LinhasDaConvocacao
{
    public static async Task<LinhasDaInscricao> LerAsync(
        UniPlusDbContext contexto, Guid inscricaoId, IReadOnlyCollection<string> formularioCodigos, Guid convocacaoId,
        CancellationToken cancellationToken)
    {
        List<PreenchimentoDoFormularioRecord> preenchimentos = await contexto.PreenchimentosDoFormulario.AsNoTracking()
            .Where(p => p.InscricaoId == inscricaoId && formularioCodigos.Contains(p.FormularioCodigo!) && p.ConvocacaoId != null)
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        Guid[] ids = [.. preenchimentos.Select(static p => p.Id)];
        Guid[] daConvocacao = [.. preenchimentos.Where(p => p.ConvocacaoId == convocacaoId).Select(static p => p.Id)];
        return new(
            await LinhasDaInscricao.RespostasParaGravar(contexto.RespostasDaInscricao.AsNoTracking(), inscricaoId, ids).ToListAsync(cancellationToken).ConfigureAwait(false),
            await LinhasDaInscricao.EnderecosParaGravar(contexto.EnderecosDaInscricao.AsNoTracking(), inscricaoId, ids).ToListAsync(cancellationToken).ConfigureAwait(false),
            await LinhasDaInscricao.PessoasParaGravar(contexto.OcorrenciasDeGrupoDaInscricao.AsNoTracking(), inscricaoId, ids).ToListAsync(cancellationToken).ConfigureAwait(false),
            await LinhasDaInscricao.AceitesParaGravar(contexto.AceitesDaInscricao.AsNoTracking(), inscricaoId, daConvocacao).ToListAsync(cancellationToken).ConfigureAwait(false),
            preenchimentos);
    }
}
