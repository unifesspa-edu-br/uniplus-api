namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Readers;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;

public sealed class LeitorDasEdicoesDoEnem(UniPlusDbContext context) : ILeitorDasEdicoesDoEnem
{
    public async Task<IReadOnlyList<ResumoDaEdicaoDoEnem>> ResumirAsync(
        Guid processoSeletivoId, Guid etapaProcessoId, IReadOnlyCollection<string> edicoesCodigo, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(edicoesCodigo);
        string[] codigos = [.. edicoesCodigo];
        if (codigos.Length == 0) return [];
        Dictionary<string, int> inscricoes = await ContarInscricoesAsync(processoSeletivoId, codigos, cancellationToken).ConfigureAwait(false);
        Dictionary<string, ResumoDoUltimoEnvio> envios = await BuscarEnviosAsync(processoSeletivoId, etapaProcessoId, codigos, cancellationToken).ConfigureAwait(false);
        Dictionary<Guid, ResumoDosRecebimentos> recebimentos = await BuscarRecebimentosAsync(
            [.. envios.Values.Select(static envio => envio.Id)], cancellationToken).ConfigureAwait(false);
        Dictionary<string, int> pendentes = await ContarConflitosPendentesAsync(processoSeletivoId, etapaProcessoId, codigos, cancellationToken).ConfigureAwait(false);
        return [.. codigos.Select(codigo => MontarResumo(codigo, inscricoes, envios, recebimentos, pendentes))];
    }

    private async Task<Dictionary<string, int>> ContarConflitosPendentesAsync(Guid processoId, Guid etapaId, string[] codigos, CancellationToken cancellationToken)
    {
        IQueryable<Guid> pendentes = ConflitosPendentesDoRetornoDoInep.Consultar(context);
        IQueryable<PresencaNoLote> vigentes = VigenciaDasNotasDoEnem.InscricoesVigentes(context);
        var contagens = await (from ocorrencia in context.OcorrenciasDoLoteDeNotas.AsNoTracking()
                               join lote in context.LotesDeNotasDoEnem.AsNoTracking() on ocorrencia.LoteId equals lote.Id
                               where lote.ProcessoSeletivoId == processoId && lote.EtapaProcessoId == etapaId && codigos.Contains(lote.EdicaoCodigo)
                                   && pendentes.Contains(ocorrencia.Id) && vigentes.Any(p => p.LoteId == lote.Id && p.InscricaoId == ocorrencia.InscricaoId)
                               group ocorrencia by lote.EdicaoCodigo into grupo
                               select new { Codigo = grupo.Key, Total = grupo.Select(o => o.InscricaoId).Distinct().Count() })
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        return contagens.ToDictionary(item => item.Codigo, item => item.Total, StringComparer.Ordinal);
    }

    private async Task<Dictionary<string, int>> ContarInscricoesAsync(Guid processoId, string[] codigos, CancellationToken cancellationToken)
    {
        IQueryable<RespostaDaInscricaoRecord> respostas = InscritosDaEdicaoDoEnem.EdicoesEscolhidas(context.RespostasDaInscricao.AsNoTracking());
        IQueryable<InscricaoRecord> inscricoes = context.Inscricoes.AsNoTracking();
        var contagens = await respostas.Where(resposta => resposta.ValorCodigo != null && codigos.Contains(resposta.ValorCodigo)
                && inscricoes.Any(inscricao => inscricao.Id == resposta.InscricaoId
                    && inscricao.ProcessoSeletivoId == processoId && inscricao.Situacao == SituacaoInscricao.Enviada))
            .GroupBy(resposta => resposta.ValorCodigo!).Select(grupo => new { Codigo = grupo.Key, Total = grupo.Select(resposta => resposta.InscricaoId).Distinct().Count() })
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        return contagens.ToDictionary(static item => item.Codigo, static item => item.Total, StringComparer.Ordinal);
    }

    private async Task<Dictionary<string, ResumoDoUltimoEnvio>> BuscarEnviosAsync(Guid processoId, Guid etapaId, string[] codigos, CancellationToken cancellationToken)
    {
        IQueryable<GeracaoDeEnvioAoInep> geracoes = context.GeracoesDeEnvioAoInep.AsNoTracking();
        List<EnvioLido> envios = await ProjetarEnvios(UltimosEnvios(geracoes, processoId, etapaId, codigos)).ToListAsync(cancellationToken).ConfigureAwait(false);
        return envios.ToDictionary(static envio => envio.EdicaoCodigo,
            static envio => new ResumoDoUltimoEnvio(envio.Id, envio.GeradoEm, envio.TotalDeCpfs, envio.TotalDePartes), StringComparer.Ordinal);
    }

    private static IQueryable<GeracaoDeEnvioAoInep> UltimosEnvios(
        IQueryable<GeracaoDeEnvioAoInep> geracoes, Guid processoId, Guid etapaId, string[] codigos)
    {
        IQueryable<GeracaoDeEnvioAoInep> escopo = geracoes.Where(geracao => geracao.ProcessoSeletivoId == processoId
            && geracao.EtapaProcessoId == etapaId && codigos.Contains(geracao.EdicaoCodigo));
        IOrderedQueryable<GeracaoDeEnvioAoInep> ordenados = escopo.PorMaisRecente();
        return escopo.Where(geracao => geracao.Id == ordenados.Where(outro => outro.EdicaoCodigo == geracao.EdicaoCodigo)
            .Select(outro => outro.Id).FirstOrDefault());
    }

    private static IQueryable<EnvioLido> ProjetarEnvios(IQueryable<GeracaoDeEnvioAoInep> geracoes) =>
        geracoes.Select(geracao => new EnvioLido(geracao.EdicaoCodigo, geracao.Id, geracao.GeradoEm, geracao.TotalDeCpfs,
            geracao.InscricoesNasPartes.Select(parte => parte.NumeroDaParte).Distinct().Count()));

    private sealed record EnvioLido(string EdicaoCodigo, Guid Id, DateTimeOffset GeradoEm, int TotalDeCpfs, int TotalDePartes);

    private async Task<Dictionary<Guid, ResumoDosRecebimentos>> BuscarRecebimentosAsync(Guid[] envios, CancellationToken cancellationToken)
    {
        IQueryable<OcorrenciaDoLoteDeNotas> ocorrencias = context.OcorrenciasDoLoteDeNotas.AsNoTracking();
        var registros = await context.RecebimentosDePartesDoEnvio.AsNoTracking().Where(recebimento => envios.Contains(recebimento.GeracaoDeEnvioId))
            .Select(recebimento => new
            {
                recebimento.GeracaoDeEnvioId,
                recebimento.NumeroDaParte,
                recebimento.ImportacaoId,
                Ocorrencias = ocorrencias.Count(ocorrencia => ocorrencia.LoteId == recebimento.ImportacaoId)
            })
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        return registros.GroupBy(static recebimento => recebimento.GeracaoDeEnvioId).ToDictionary(static grupo => grupo.Key,
            static grupo => new ResumoDosRecebimentos(grupo.Select(recebimento => recebimento.NumeroDaParte).Distinct().Count(),
                grupo.DistinctBy(recebimento => recebimento.ImportacaoId).Sum(recebimento => recebimento.Ocorrencias)));
    }

    private static ResumoDaEdicaoDoEnem MontarResumo(string codigo, Dictionary<string, int> inscricoes,
        Dictionary<string, ResumoDoUltimoEnvio> envios, Dictionary<Guid, ResumoDosRecebimentos> recebimentos, Dictionary<string, int> pendentes)
    {
        ResumoDoUltimoEnvio? envio = envios.GetValueOrDefault(codigo);
        ResumoDosRecebimentos? recebido = envio is null ? null : recebimentos.GetValueOrDefault(envio.Id);
        return new(codigo, inscricoes.GetValueOrDefault(codigo), envio, recebido?.Partes ?? 0, recebido?.Ocorrencias ?? 0, pendentes.GetValueOrDefault(codigo));
    }

    private sealed record ResumoDosRecebimentos(int Partes, int Ocorrencias);
}
