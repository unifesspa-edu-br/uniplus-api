namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

internal sealed class AgendaDasBancasRepository(UniPlusDbContext contexto, IOptions<TravaDoProcessoOptions> opcoes, IUniPlusEncryptionService encryption, IUniPlusBlindIndexService blindIndex) : IAgendaDasBancasRepository
{
    private readonly SituacaoGuardadaDaPresenca _guarda = new(encryption, blindIndex);
    private readonly BloqueioDeLinhaComEsperaLimitada _bloqueio = new(contexto, opcoes.Value);

    public async Task<IReadOnlyList<HorarioOcupadoDaBanca>> ListarHorariosOcupadosAsync(
        Guid processoId, IReadOnlyCollection<Guid> bancaIds, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        IQueryable<ParticipanteDaSessao> vigentes = ParticipacaoVigente.Entre(contexto.ParticipantesDaSessao);
        return await contexto.SessoesDaBanca.AsNoTracking()
            .Where(s => s.ProcessoSeletivoId == processoId && bancaIds.Contains(s.BancaId) && s.TerminaEm > instante
                && vigentes.Any(p => p.SessaoId == s.Id))
            .Select(s => new HorarioOcupadoDaBanca(s.BancaId, s.IniciaEm, s.TerminaEm))
            .ToListAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<Guid>> ListarBancasDaConvocacaoEmSessoesFuturasAsync(
        Guid processoId, Guid convocacaoId, DateTimeOffset agora, CancellationToken cancellationToken) =>
        await (from participante in ParticipacaoVigente.Entre(contexto.ParticipantesDaSessao)
               join sessao in contexto.SessoesDaBanca on participante.SessaoId equals sessao.Id
               join par in AvaliacaoNaBanca.Todas(contexto) on participante.AvaliacaoId equals par.AvaliacaoId
               where sessao.ProcessoSeletivoId == processoId && sessao.IniciaEm > agora && par.Encaminhamento.ConvocacaoId == convocacaoId
               select sessao.BancaId).Distinct().ToListAsync(cancellationToken).ConfigureAwait(false);

    public async Task<IReadOnlyList<SessaoAgendada>> ListarSessoesFuturasComSalasAsync(
        Guid processoId, IReadOnlyCollection<Guid> bancaIds, DateTimeOffset agora, CancellationToken cancellationToken)
    {
        var encontradas = await contexto.SessoesDaBanca.AsNoTracking()
            .Where(s => s.ProcessoSeletivoId == processoId && bancaIds.Contains(s.BancaId) && s.IniciaEm > agora && s.Salas != null)
            .Select(s => new { s.Id, s.BancaId }).ToListAsync(cancellationToken).ConfigureAwait(false);
        foreach (var banca in encontradas.GroupBy(s => s.BancaId).OrderBy(g => g.Key))
            await TravarSessoesAsync([.. banca.Select(s => s.Id)], banca.Key, cancellationToken).ConfigureAwait(false);
        Guid[] ids = [.. encontradas.Select(s => s.Id)];
        if (ids.Length == 0) return [];
        return await contexto.SessoesDaBanca.Where(s => ids.Contains(s.Id) && s.IniciaEm > agora && s.Salas != null)
            .OrderBy(s => s.Id).ToListAsync(cancellationToken).ConfigureAwait(false);
    }

    public Task TravarSessoesAsync(IReadOnlyCollection<Guid> sessaoIds, Guid bancaId, CancellationToken cancellationToken) =>
        _bloqueio.AdquirirAsync(InstrucaoDeBloqueio.SessoesDaBanca, sessaoIds, bancaId, cancellationToken);

    public async Task<IReadOnlyList<Guid>> ListarSessoesDasParticipacoesAsync(
        IReadOnlyCollection<Guid> participacaoIds, Guid bancaId, CancellationToken cancellationToken) =>
        await (from participante in contexto.ParticipantesDaSessao
               join sessao in contexto.SessoesDaBanca on participante.SessaoId equals sessao.Id
               where sessao.BancaId == bancaId && participacaoIds.Contains(participante.Id)
               select sessao.Id)
            .Distinct().ToListAsync(cancellationToken).ConfigureAwait(false);

    public async Task<IReadOnlyList<Guid>> ListarAvaliacoesAsync(
        IReadOnlyCollection<Guid> convocacaoIds, Guid bancaId, CancellationToken cancellationToken) =>
        await AvaliacaoNaBanca.Da(contexto, bancaId).Where(par => convocacaoIds.Contains(par.Encaminhamento.ConvocacaoId))
            .Select(par => par.AvaliacaoId).ToListAsync(cancellationToken).ConfigureAwait(false);

    public async Task<IReadOnlyList<Guid>> ListarAvaliacoesDaSessaoAsync(IReadOnlyCollection<Guid> sessaoIds, CancellationToken cancellationToken) =>
        await ParticipacaoVigente.Entre(contexto.ParticipantesDaSessao).Where(participante => sessaoIds.Contains(participante.SessaoId))
            .Select(participante => participante.AvaliacaoId).Distinct().ToListAsync(cancellationToken).ConfigureAwait(false);

    public Task<LinksCifradosDaSessao?> ObterLinksAsync(Guid sessaoId, Guid bancaId, CancellationToken cancellationToken) =>
        contexto.SessoesDaBanca.Where(sessao => sessao.Id == sessaoId && sessao.BancaId == bancaId)
            .Select(sessao => new LinksCifradosDaSessao(sessao.LinkDaEntrevista, sessao.LinkDaDiscussao))
            .SingleOrDefaultAsync(cancellationToken);

    public Task<SessaoAgendada?> ObterNaBancaAsync(Guid sessaoId, Guid bancaId, CancellationToken cancellationToken) =>
        contexto.SessoesDaBanca.SingleOrDefaultAsync(sessao => sessao.Id == sessaoId && sessao.BancaId == bancaId, cancellationToken);

    public async Task<IReadOnlyList<AvaliacaoNaAgenda>> ListarAvaliacoesNaAgendaAsync(
        BancaNaChamada banca, IReadOnlyCollection<Guid> convocacaoIds, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(banca);
        List<AvaliacaoComParticipacao> lidas = await NaAgenda(banca, convocacaoIds).ToListAsync(cancellationToken).ConfigureAwait(false);
        Dictionary<Guid, SituacaoParaRemarcar> situacoes = await LerSituacoesAsync(lidas, cancellationToken).ConfigureAwait(false);
        return [.. lidas.Select(lida => new AvaliacaoNaAgenda(lida.AvaliacaoId, lida.ConvocacaoId, banca.BancaId, banca.ChamadaId,
            lida is { ParticipacaoId: { } participacaoId, Sessao: { } sessao }
                ? new(participacaoId, sessao) { ParaRemarcar = situacoes.GetValueOrDefault(participacaoId) } : null))];
    }

    public async Task<IReadOnlyList<Guid>> ListarConvocacoesQueJaParticiparamAsync(Guid sessaoId, CancellationToken cancellationToken) =>
        await (from participante in contexto.ParticipantesDaSessao
               join par in AvaliacaoNaBanca.Todas(contexto) on participante.AvaliacaoId equals par.AvaliacaoId
               where participante.SessaoId == sessaoId
               select par.Encaminhamento.ConvocacaoId)
            .Distinct().ToListAsync(cancellationToken).ConfigureAwait(false);

    public async Task<IReadOnlyList<PresencaDaParticipacao>> ListarPresencasAsync(
        Guid sessaoId, IReadOnlyCollection<Guid> participacaoIds, CancellationToken cancellationToken)
    {
        List<ParticipacaoComPresenca> lidas = await Presencas(sessaoId, participacaoIds).ToListAsync(cancellationToken).ConfigureAwait(false);
        foreach (ParticipacaoComPresenca lida in lidas.Where(static x => x.Vigente is not null))
            await _guarda.RestaurarAsync(lida.Vigente!, cancellationToken).ConfigureAwait(false);
        return [.. lidas.Select(static lida => new PresencaDaParticipacao(
            lida.ParticipacaoId, lida.UltimoNumero ?? 0, lida.Vigente, lida.TemVotoVigente, lida.TemParecerVigente))];
    }

    public Task<int> ContarSessoesMarcadasAsync(Guid bancaId, DateTimeOffset agora, CancellationToken cancellationToken)
    {
        IQueryable<ParticipanteDaSessao> vigentes = ParticipacaoVigente.Entre(contexto.ParticipantesDaSessao);
        return contexto.SessoesDaBanca
            .Where(sessao => sessao.BancaId == bancaId && sessao.TerminaEm > agora && vigentes.Any(vigente => vigente.SessaoId == sessao.Id))
            .CountAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<RegistroDaBancaNaParticipacao>> ListarRegistrosDaSessaoAsync(Guid sessaoId, CancellationToken cancellationToken)
    {
        List<RegistroDaBancaNaParticipacao> resultado = [];
        int deslocamento = 0;
        List<ParticipacaoComPresenca> bloco;
        do
        {
            bloco = await RegistrosDaSessao(sessaoId)
                .Skip(deslocamento).Take(100).ToListAsync(cancellationToken).ConfigureAwait(false);
            resultado.AddRange(await RestaurarRegistrosAsync(bloco, cancellationToken).ConfigureAwait(false));
            deslocamento += bloco.Count;
        }
        while (bloco.Count == 100);
        return resultado;
    }

    public async Task<bool> TemFaltaVigenteAsync(Guid avaliacaoId, CancellationToken cancellationToken) =>
        (await ListarFaltasVigentesAsync([avaliacaoId], cancellationToken).ConfigureAwait(false)).Count > 0;

    public async Task<Guid> LerMotivoDaFaltaPublicadaAsync(FaltaPublicadaDaAvaliacao falta, CancellationToken cancellationToken)
    {
        PresencaNaSessao presenca = await (from registro in contexto.PresencasNaSessao.AsNoTracking()
                                           join participante in contexto.ParticipantesDaSessao on registro.ParticipacaoId equals participante.Id
                                           where registro.Id == falta.PresencaId && participante.AvaliacaoId == falta.AvaliacaoId
                                           select registro).SingleAsync(cancellationToken).ConfigureAwait(false);
        await _guarda.RestaurarAsync(presenca, cancellationToken).ConfigureAwait(false);
        return presenca.Situacao == SituacaoDaPresenca.Falta && presenca.MotivoId is { } motivo
            ? motivo : throw new InvalidOperationException("O registro publicado não contém uma falta com motivo.");
    }

    public async Task<IReadOnlyList<FaltaVigente>> ListarFaltasVigentesAsync(
        IReadOnlyCollection<Guid> avaliacaoIds, CancellationToken cancellationToken)
    {
        List<FaltaVigente> faltas = [];
        int deslocamento = 0;
        List<PresencaDaAvaliacao> presencas;
        do
        {
            presencas = await FaltasDasAvaliacoes(avaliacaoIds).AsNoTracking()
                .Skip(deslocamento).Take(100).ToListAsync(cancellationToken).ConfigureAwait(false);
            faltas.AddRange(await RestaurarFaltasAsync(presencas, cancellationToken).ConfigureAwait(false));
            deslocamento += presencas.Count;
        }
        while (presencas.Count == 100);
        return faltas;
    }

    private async Task<List<FaltaVigente>> RestaurarFaltasAsync(List<PresencaDaAvaliacao> presencas, CancellationToken cancellationToken)
    {
        foreach (PresencaDaAvaliacao registro in presencas)
            await _guarda.RestaurarAsync(registro.Presenca, cancellationToken).ConfigureAwait(false);
        return [.. presencas.Where(static registro => registro.Presenca.Situacao == SituacaoDaPresenca.Falta)
            .Select(static registro => new FaltaVigente(registro.AvaliacaoId, registro.Presenca.Id, registro.Presenca.MotivoId))];
    }

    public Task<ChamadaNaBanca?> ObterChamadaAsync(BancaNaChamada banca, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(banca);
        return contexto.EncaminhamentosDaConvocacao
            .Where(encaminhamento => encaminhamento.ProcessoSeletivoId == banca.ProcessoSeletivoId && encaminhamento.BancaId == banca.BancaId &&
                encaminhamento.ChamadaId == banca.ChamadaId)
            .OrderBy(encaminhamento => encaminhamento.Id)
            .Select(encaminhamento => new ChamadaNaBanca(encaminhamento.VersaoConfiguracaoId))
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Guid>> ListarParticipacoesVigentesAsync(Guid sessaoId, CancellationToken cancellationToken) =>
        await VigentesDaSessao(sessaoId).ToListAsync(cancellationToken).ConfigureAwait(false);

    public async Task<IReadOnlyList<PessoaMarcadaNaSessao>> ListarPessoasMarcadasAsync(Guid sessaoId, CancellationToken cancellationToken)
    {
        List<(Guid InscricaoId, Guid ConvocacaoId)> pessoas = await ConsultarPessoasMarcadasAsync(sessaoId, cancellationToken).ConfigureAwait(false);
        List<(Guid Id, Guid InscricaoId, Guid? ConvocacaoId)> envios =
            await ConsultarEnviosAsync([.. pessoas.Select(static p => p.ConvocacaoId)], cancellationToken).ConfigureAwait(false);
        return [.. pessoas.Select(p => new PessoaMarcadaNaSessao(p.InscricaoId, p.ConvocacaoId,
            envios.Where(e => e.InscricaoId == p.InscricaoId && e.ConvocacaoId == p.ConvocacaoId).Select(static e => e.Id).ToHashSet()))];
    }

    public async Task<IReadOnlyList<PessoaMarcadaNaSessao>> ListarEnviosDasConvocacoesAsync(
        IReadOnlyCollection<Guid> convocacoes, CancellationToken cancellationToken)
    {
        List<(Guid Id, Guid InscricaoId, Guid? ConvocacaoId)> envios = await ConsultarEnviosAsync([.. convocacoes], cancellationToken).ConfigureAwait(false);
        return [.. envios.GroupBy(static e => (e.InscricaoId, ConvocacaoId: e.ConvocacaoId!.Value))
            .Select(static grupo => new PessoaMarcadaNaSessao(grupo.Key.InscricaoId, grupo.Key.ConvocacaoId, grupo.Select(static e => e.Id).ToHashSet()))];
    }

    private async Task<List<(Guid InscricaoId, Guid ConvocacaoId)>> ConsultarPessoasMarcadasAsync(Guid sessaoId, CancellationToken cancellationToken)
    {
        var pessoas = await (from participante in ParticipacaoVigente.Entre(contexto.ParticipantesDaSessao)
                             join par in AvaliacaoNaBanca.Todas(contexto) on participante.AvaliacaoId equals par.AvaliacaoId
                             where participante.SessaoId == sessaoId
                             select new { par.Encaminhamento.InscricaoId, par.Encaminhamento.ConvocacaoId })
            .Distinct().ToListAsync(cancellationToken).ConfigureAwait(false);
        return [.. pessoas.Select(static p => (p.InscricaoId, p.ConvocacaoId))];
    }

    private async Task<List<(Guid Id, Guid InscricaoId, Guid? ConvocacaoId)>> ConsultarEnviosAsync(Guid[] convocacoes, CancellationToken cancellationToken)
    {
        var envios = await contexto.PreenchimentosDoFormulario.AsNoTracking()
            .Where(p => p.ConvocacaoId != null && convocacoes.Contains(p.ConvocacaoId.Value) && p.RecursoId == null && p.Situacao == SituacaoDoPreenchimento.Enviado)
            .Select(p => new { p.Id, p.InscricaoId, p.ConvocacaoId }).ToListAsync(cancellationToken).ConfigureAwait(false);
        return [.. envios.Select(static e => (e.Id, e.InscricaoId, e.ConvocacaoId))];
    }

    public Task<SessaoDaParticipacao?> ObterSessaoDaParticipacaoAsync(Guid participacaoId, CancellationToken cancellationToken) =>
        (from participante in contexto.ParticipantesDaSessao
         join sessao in contexto.SessoesDaBanca on participante.SessaoId equals sessao.Id
         where participante.Id == participacaoId
         select new SessaoDaParticipacao(sessao.Id, sessao.BancaId)).SingleOrDefaultAsync(cancellationToken);

    public async Task<ParticipacaoParaAvisar?> ObterParaAvisarAsync(Guid participacaoId, CancellationToken cancellationToken)
    {
        LinhaDoAviso? linha = await ParaAvisar(participacaoId).SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        if (linha is null) return null;
        List<ParticipacaoAnteriorAvisada> anteriores = await Anteriores(linha.AvaliacaoId, participacaoId)
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        return new(participacaoId, linha.InscricaoId, linha.Vigente, linha.TemParticipacaoAnterior, linha.Sessao, anteriores);
    }

    public void Adicionar(SessaoAgendada sessao, IReadOnlyCollection<ParticipanteDaSessao> participantes)
    {
        ArgumentNullException.ThrowIfNull(sessao);
        contexto.SessoesDaBanca.Add(sessao);
        Adicionar(participantes);
    }

    public void Adicionar(AlteracaoDaSessao alteracao)
    {
        ArgumentNullException.ThrowIfNull(alteracao);
        contexto.AlteracoesDaSessao.Add(alteracao);
    }

    public void Adicionar(IReadOnlyCollection<ParticipanteDaSessao> participantes)
    {
        ArgumentNullException.ThrowIfNull(participantes);
        contexto.ParticipantesDaSessao.AddRange(participantes);
    }

    public async Task AdicionarPresencasAsync(IReadOnlyCollection<PresencaNaSessao> presencas, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(presencas);
        foreach (PresencaNaSessao presenca in presencas)
            await _guarda.GuardarAsync(presenca, cancellationToken).ConfigureAwait(false);
        await contexto.PresencasNaSessao.AddRangeAsync(presencas, cancellationToken).ConfigureAwait(false);
    }

    internal IQueryable<ParticipacaoComPresenca> Presencas(Guid sessaoId, IReadOnlyCollection<Guid> participacaoIds)
    {
        IQueryable<PresencaNaSessao> todas = contexto.PresencasNaSessao;
        IQueryable<PresencaNaSessao> vigentes = PresencasVigentes.Todas(contexto);
        IQueryable<Guid> comVoto = RegistrosDaBanca.AvaliacoesComVoto(contexto);
        IQueryable<Guid> comParecer = RegistrosDaBanca.AvaliacoesComParecer(contexto);
        return from participante in ParticipacaoVigente.Entre(contexto.ParticipantesDaSessao)
               where participante.SessaoId == sessaoId && participacaoIds.Contains(participante.Id)
               from vigente in vigentes.Where(dela => dela.ParticipacaoId == participante.Id).DefaultIfEmpty()
               select new ParticipacaoComPresenca(participante.Id,
                   todas.Where(dela => dela.ParticipacaoId == participante.Id).Max(dela => (int?)dela.Numero), vigente,
                   comVoto.Contains(participante.AvaliacaoId), comParecer.Contains(participante.AvaliacaoId));
    }

    internal IQueryable<ParticipacaoComPresenca> RegistrosDaSessao(Guid sessaoId) =>
        RegistrosDaBanca.De(contexto,
            ParticipacaoVigente.Entre(contexto.ParticipantesDaSessao).Where(participante => participante.SessaoId == sessaoId));

    internal IQueryable<ParticipacaoComPresenca> RegistrosDasParticipacoes(IReadOnlyCollection<Guid> participacaoIds) =>
        RegistrosDaBanca.DasParticipacoes(contexto, participacaoIds);

    internal IQueryable<PresencaDaAvaliacao> FaltasDasAvaliacoes(IReadOnlyCollection<Guid> avaliacaoIds) =>
        from participante in ParticipacaoVigente.Entre(contexto.ParticipantesDaSessao)
        join presenca in PresencasVigentes.Todas(contexto) on participante.Id equals presenca.ParticipacaoId
        where avaliacaoIds.Contains(participante.AvaliacaoId)
        orderby presenca.Id
        select new PresencaDaAvaliacao(participante.AvaliacaoId, presenca);

    internal sealed record PresencaDaAvaliacao(Guid AvaliacaoId, PresencaNaSessao Presenca);

    internal IQueryable<AvaliacaoComParticipacao> NaAgenda(BancaNaChamada banca, IReadOnlyCollection<Guid> convocacaoIds)
    {
        IQueryable<ParticipanteDaSessao> vigentes = ParticipacaoVigente.Entre(contexto.ParticipantesDaSessao);
        IQueryable<SessaoAgendada> sessoes = contexto.SessoesDaBanca;
        return from par in AvaliacaoNaBanca.Da(contexto, banca.BancaId)
               where par.Encaminhamento.ChamadaId == banca.ChamadaId && convocacaoIds.Contains(par.Encaminhamento.ConvocacaoId)
               from participante in vigentes.Where(vigente => vigente.AvaliacaoId == par.AvaliacaoId).DefaultIfEmpty()
               from sessao in sessoes.Where(dela => dela.Id == participante!.SessaoId).DefaultIfEmpty()
               select new AvaliacaoComParticipacao(par.AvaliacaoId, par.Encaminhamento.ConvocacaoId, (Guid?)participante!.Id, sessao);
    }

    private async Task<Dictionary<Guid, SituacaoParaRemarcar>> LerSituacoesAsync(
        IReadOnlyList<AvaliacaoComParticipacao> lidas, CancellationToken cancellationToken)
    {
        Guid[] participacaoIds = [.. lidas.Select(static lida => lida.ParticipacaoId).OfType<Guid>()];
        List<ParticipacaoComPresenca> registros = await RegistrosDasParticipacoes(participacaoIds).ToListAsync(cancellationToken).ConfigureAwait(false);
        List<RegistroDaBancaNaParticipacao> restaurados = await RestaurarRegistrosAsync(registros, cancellationToken).ConfigureAwait(false);
        return restaurados.ToDictionary(static registro => registro.ParticipacaoId, static registro => registro.ParaRemarcar);
    }

    internal async Task<List<RegistroDaBancaNaParticipacao>> RestaurarRegistrosAsync(
        IEnumerable<ParticipacaoComPresenca> registros, CancellationToken cancellationToken)
    {
        List<RegistroDaBancaNaParticipacao> resultado = [];
        foreach (ParticipacaoComPresenca registro in registros)
        {
            await _guarda.RestaurarAsync(registro.Vigente!, cancellationToken).ConfigureAwait(false);
            resultado.Add(new(registro.ParticipacaoId, registro.Vigente!.Situacao, registro.TemVotoVigente, registro.TemParecerVigente));
        }
        return resultado;
    }

    internal IQueryable<Guid> VigentesDaSessao(Guid sessaoId) =>
        ParticipacaoVigente.Entre(contexto.ParticipantesDaSessao)
            .Where(participante => participante.SessaoId == sessaoId).Select(participante => participante.Id);

    internal IQueryable<LinhaDoAviso> ParaAvisar(Guid participacaoId)
    {
        IQueryable<ParticipanteDaSessao> vigentes = ParticipacaoVigente.Entre(contexto.ParticipantesDaSessao);
        return from participante in contexto.ParticipantesDaSessao
               join sessao in contexto.SessoesDaBanca on participante.SessaoId equals sessao.Id
               join par in AvaliacaoNaBanca.Todas(contexto) on participante.AvaliacaoId equals par.AvaliacaoId
               where participante.Id == participacaoId
               select new LinhaDoAviso(participante.AvaliacaoId, par.Encaminhamento.InscricaoId,
                   vigentes.Any(vigente => vigente.Id == participante.Id),
                   participante.ParticipacaoAnteriorId != null,
                   new SessaoParaAvisar(sessao.ProcessoSeletivoId, sessao.BancaId, sessao.Forma, sessao.IniciaEm, sessao.TerminaEm,
                       sessao.AgendadaEm, sessao.NumeroDoAviso));
    }

    internal IQueryable<ParticipacaoAnteriorAvisada> Anteriores(Guid avaliacaoId, Guid participacaoId) =>
        from participante in contexto.ParticipantesDaSessao
        join sessao in contexto.SessoesDaBanca on participante.SessaoId equals sessao.Id
        where participante.AvaliacaoId == avaliacaoId && participante.Id != participacaoId
        select new ParticipacaoAnteriorAvisada(participante.Id, sessao.NumeroDoAviso);

    internal sealed record LinhaDoAviso(Guid AvaliacaoId, Guid InscricaoId, bool Vigente, bool TemParticipacaoAnterior, SessaoParaAvisar Sessao);

    internal sealed record AvaliacaoComParticipacao(Guid AvaliacaoId, Guid ConvocacaoId, Guid? ParticipacaoId, SessaoAgendada? Sessao);

    internal sealed record ParticipacaoComPresenca(
        Guid ParticipacaoId, int? UltimoNumero, PresencaNaSessao? Vigente, bool TemVotoVigente, bool TemParecerVigente);
}
