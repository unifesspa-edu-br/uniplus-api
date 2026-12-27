namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;

internal sealed class JulgamentosDoDefinitivoRepository(
    UniPlusDbContext contexto, IUniPlusEncryptionService encryption, IUniPlusBlindIndexService blindIndex) : IJulgamentosDoDefinitivoRepository
{
    private readonly ResultadoGuardadoDoJulgamento _resultado = new(encryption, blindIndex);

    public void AdicionarVarios(IReadOnlyCollection<JulgamentoDoDefinitivo> julgamentos)
    {
        ArgumentNullException.ThrowIfNull(julgamentos);
        contexto.Set<JulgamentoDoDefinitivo>().AddRange(julgamentos);
    }

    public async Task<IReadOnlyList<(Guid InscricaoId, Guid JulgamentoId, Guid? ChamadaId)>> ListarDecididosDosPrazosAsync(
        IReadOnlyCollection<Guid> prazosIds, CancellationToken cancellationToken = default)
    {
        var linhas = await DecididosDosPrazos(prazosIds).Select(static julgamento => new { julgamento.InscricaoId, julgamento.Id, julgamento.ChamadaId })
            .Distinct().ToListAsync(cancellationToken).ConfigureAwait(false);
        return [.. linhas.Select(static linha => (linha.InscricaoId, linha.Id, linha.ChamadaId))];
    }

    private IQueryable<JulgamentoDeRecurso> DecididosDosPrazos(IReadOnlyCollection<Guid> prazosIds)
    {
        IQueryable<VersaoDoRecurso> versoes = contexto.VersoesDoRecurso;
        return from recurso in contexto.RecursosApresentados.AsNoTracking()
               join recorrida in contexto.DecisoesRecorridas on recurso.Id equals recorrida.RecursoId
               join reunido in contexto.RecursosDoJulgamento on recorrida.Id equals reunido.DecisaoRecorridaId
               join julgamento in contexto.JulgamentosDeRecurso on reunido.JulgamentoId equals julgamento.Id
               join decisao in contexto.Set<DecisaoDeRecurso>() on julgamento.Id equals decisao.JulgamentoId
               where prazosIds.Contains(recurso.PrazoDeRecursoId)
                   && versoes.Any(versao => versao.RecursoId == recurso.Id && versao.Numero >= recorrida.VersaoEmQueEntrou
                       && !versoes.Any(seguinte => seguinte.RecursoId == recurso.Id && seguinte.Numero > versao.Numero))
               select julgamento;
    }

    public async Task<IReadOnlyList<RecursoComDefinitivoPublicado>> ListarRecursosComDefinitivoPublicadoAsync(
        Guid atoId, CancellationToken cancellationToken = default)
    {
        List<RecursoEJulgamento> linhas = await Consulta(contexto, atoId).ToListAsync(cancellationToken).ConfigureAwait(false);
        foreach (DecisaoDeRecurso decisao in linhas.Select(static linha => linha.Decisao).DistinctBy(static decisao => decisao.Id))
        {
            await _resultado.RestaurarAsync(decisao, cancellationToken).ConfigureAwait(false);
        }
        return [.. linhas.Select(static linha => new RecursoComDefinitivoPublicado(linha.RecursoId, linha.Julgamento.InscricaoId,
            linha.Julgamento.Id, linha.Julgamento.TipoDeDecisao, linha.Decisao.Sentido == SentidoDoMotivo.Favoravel))];
    }

    public async Task<IReadOnlyList<DecisaoPublicadaDoRecurso>> ListarDecisoesPublicadasAsync(
        Guid recursoId, IReadOnlyCollection<Guid> decisoesRecorridas, CancellationToken cancellationToken = default)
    {
        List<DecisaoComPublicacao> linhas = await ConsultaDasDecisoes(contexto, recursoId)
            .Where(linha => decisoesRecorridas.Contains(linha.Recorrida.Id)).ToListAsync(cancellationToken).ConfigureAwait(false);
        foreach (DecisaoDeRecurso decisao in linhas.Select(static linha => linha.Decisao).DistinctBy(static decisao => decisao.Id))
        {
            await _resultado.RestaurarAsync(decisao, cancellationToken).ConfigureAwait(false);
        }
        return [.. linhas.GroupBy(static linha => (linha.Decisao.JulgamentoId, linha.Recorrida.Id))
            .Select(static grupo => Projetar(grupo.MinBy(static linha => linha.OrdemDeRegistro) ?? throw new InvalidOperationException()))];
    }

    private static IQueryable<DecisaoComPublicacao> ConsultaDasDecisoes(UniPlusDbContext contexto, Guid recursoId)
    {
        return from publicado in JulgamentosPublicadosDoRecurso(contexto, recursoId)
               join decisao in contexto.Set<DecisaoDeRecurso>() on publicado.JulgamentoId equals decisao.JulgamentoId
               join proposta in contexto.Set<PropostaDoJulgamento>() on decisao.PropostaId equals proposta.Id
               join encaminhamento in contexto.Set<EncaminhamentoDoRecurso>() on proposta.EncaminhamentoId equals encaminhamento.Id
               select new DecisaoComPublicacao
               {
                   Recorrida = publicado.Recorrida,
                   Decisao = decisao,
                   BancaId = encaminhamento.BancaId,
                   VersaoRegenteId = encaminhamento.VersaoRegenteId,
                   PublicadaEm = publicado.PublicadaEm,
                   OrdemDeRegistro = publicado.OrdemDeRegistro
               };
    }

    private static IQueryable<JulgamentoPublicadoDoRecurso> JulgamentosPublicadosDoRecurso(UniPlusDbContext contexto, Guid recursoId)
    {
        return from definitivo in contexto.Set<JulgamentoDoDefinitivo>().AsNoTrackingWithIdentityResolution()
               join ato in contexto.AtosDoProcesso on definitivo.AtoId equals ato.Id
               join reunido in contexto.RecursosDoJulgamento on definitivo.JulgamentoId equals reunido.JulgamentoId
               join recorrida in DecisoesDaVersaoAtual(contexto, recursoId) on reunido.DecisaoRecorridaId equals recorrida.Id
               join recurso in contexto.RecursosApresentados on recorrida.RecursoId equals recurso.Id
               join julgamento in contexto.JulgamentosDeRecurso on definitivo.JulgamentoId equals julgamento.Id
               select new JulgamentoPublicadoDoRecurso
               {
                   Recorrida = recorrida,
                   JulgamentoId = julgamento.Id,
                   PublicadaEm = ato.PublicadoEm,
                   OrdemDeRegistro = ato.OrdemDeRegistro
               };
    }

    private sealed record JulgamentoPublicadoDoRecurso
    {
        public DecisaoContestadaNoRecurso Recorrida { get; init; } = null!;
        public Guid JulgamentoId { get; init; }
        public DateTimeOffset PublicadaEm { get; init; }
        public long OrdemDeRegistro { get; init; }
    }

    private static IQueryable<DecisaoContestadaNoRecurso> DecisoesDaVersaoAtual(UniPlusDbContext contexto, Guid recursoId)
    {
        IQueryable<VersaoDoRecurso> versoes = contexto.VersoesDoRecurso;
        return contexto.DecisoesRecorridas.Where(recorrida => recorrida.RecursoId == recursoId
            && versoes.Any(versao => versao.RecursoId == recorrida.RecursoId && versao.Numero >= recorrida.VersaoEmQueEntrou
                && !versoes.Any(seguinte => seguinte.RecursoId == recorrida.RecursoId && seguinte.Numero > versao.Numero)));
    }

    private static DecisaoPublicadaDoRecurso Projetar(DecisaoComPublicacao linha) => new()
    {
        JulgamentoId = linha.Decisao.JulgamentoId,
        DecisaoRecorridaId = linha.Recorrida.Id,
        DecisaoRecorrida = linha.Recorrida.Decisao,
        Sentido = linha.Decisao.Sentido,
        MotivoId = linha.Decisao.MotivoId,
        ItensDoEdital = linha.Decisao.ItensDoEdital,
        Justificativa = linha.Decisao.Justificativa,
        VersaoRegenteId = linha.VersaoRegenteId,
        BancaId = linha.BancaId,
        PublicadaEm = linha.PublicadaEm,
    };

    private sealed record DecisaoComPublicacao
    {
        public DecisaoContestadaNoRecurso Recorrida { get; init; } = null!;
        public DecisaoDeRecurso Decisao { get; init; } = null!;
        public Guid BancaId { get; init; }
        public Guid VersaoRegenteId { get; init; }
        public DateTimeOffset PublicadaEm { get; init; }
        public long OrdemDeRegistro { get; init; }
    }

    internal static IQueryable<RecursoEJulgamento> Consulta(UniPlusDbContext contexto, Guid atoId)
    {
        IQueryable<VersaoDoRecurso> versoes = contexto.VersoesDoRecurso;
        IQueryable<RecursoEJulgamento> consulta = from definitivo in contexto.Set<JulgamentoDoDefinitivo>().AsNoTrackingWithIdentityResolution()
                                                  join reunido in contexto.RecursosDoJulgamento on definitivo.JulgamentoId equals reunido.JulgamentoId
                                                  join contestada in contexto.DecisoesRecorridas on reunido.DecisaoRecorridaId equals contestada.Id
                                                  join recurso in contexto.RecursosApresentados on contestada.RecursoId equals recurso.Id
                                                  join julgamento in contexto.JulgamentosDeRecurso on definitivo.JulgamentoId equals julgamento.Id
                                                  join decisao in contexto.Set<DecisaoDeRecurso>() on julgamento.Id equals decisao.JulgamentoId
                                                  where definitivo.AtoId == atoId
                                                      && versoes.Any(versao => versao.RecursoId == recurso.Id
                                                          && versao.Numero >= contestada.VersaoEmQueEntrou
                                                          && !versoes.Any(seguinte => seguinte.RecursoId == recurso.Id && seguinte.Numero > versao.Numero))
                                                  select new RecursoEJulgamento { RecursoId = recurso.Id, Julgamento = julgamento, Decisao = decisao };
        return consulta.Distinct().OrderBy(static linha => linha.RecursoId).ThenBy(static linha => linha.Julgamento.Id);
    }

    internal sealed record RecursoEJulgamento
    {
        public Guid RecursoId { get; init; }
        public JulgamentoDeRecurso Julgamento { get; init; } = null!;
        public DecisaoDeRecurso Decisao { get; init; } = null!;
    }
}
