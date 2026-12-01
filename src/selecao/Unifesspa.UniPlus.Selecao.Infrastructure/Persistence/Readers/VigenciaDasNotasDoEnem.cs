namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Readers;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;

/// <summary>
/// As consultas que decidem o que vale entre as notas do ENEM, compartilhadas pelas leituras de
/// lançamentos e de avaliações para que as duas concordem sobre a vigência: vale o lote mais recente
/// do escopo (<see cref="VigenciaDoLote"/>), e o que ele traz só vale enquanto a inscrição ainda
/// escolhe a edição do lote.
/// </summary>
internal static class VigenciaDasNotasDoEnem
{
    /// <summary>Os lotes que nenhum lote posterior do mesmo processo, etapa e edição substituiu.</summary>
    public static IQueryable<LoteDeNotasDoEnem> LotesVigentes(UniPlusDbContext context) =>
        context.LotesDeNotasDoEnem.Where(lote => !context.Set<LoteDeNotasDoEnem>().Any(mais =>
            mais.ProcessoSeletivoId == lote.ProcessoSeletivoId
            && mais.EtapaProcessoId == lote.EtapaProcessoId
            && mais.EdicaoCodigo == lote.EdicaoCodigo
            && (mais.ImportadoEm > lote.ImportadoEm
                || (mais.ImportadoEm == lote.ImportadoEm && EF.Property<long>(mais, LoteDeNotasDoEnemConfiguration.OrdemDeRegistro) > EF.Property<long>(lote, LoteDeNotasDoEnemConfiguration.OrdemDeRegistro)))));

    /// <summary>As respostas que guardam as edições do ENEM escolhidas pelas inscrições.</summary>
    public static IQueryable<RespostaDaInscricaoRecord> EdicoesEscolhidas(UniPlusDbContext context) =>
        EdicoesEscolhidas(context.RespostasDaInscricao);

    internal static IQueryable<RespostaDaInscricaoRecord> EdicoesEscolhidas(IQueryable<RespostaDaInscricaoRecord> respostas) =>
        respostas.Where(r => r.OcorrenciaId == null && r.RecursoId == null && r.DadoCodigo == EdicaoDoEnem.Dado);
}
