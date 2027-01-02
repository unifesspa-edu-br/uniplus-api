namespace Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;

using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;

internal sealed record BancaParaEntrevista(Guid Id, ComposicaoDaBanca Composicao, ComposicaoDeclarada? Declarada,
    int PessoasDaChamada, IReadOnlyList<PeriodoDeTrabalho> SessoesOcupadas);

internal sealed record EntrevistaEscolhida(Guid BancaId, DateTimeOffset Inicio, DateTimeOffset Fim);

internal sealed record EscolhaDaEntrevista(EntrevistaEscolhida? Entrevista, IReadOnlyList<MotivoDaEsperaPorEntrevista> Motivos)
{
    internal static EscolhaDaEntrevista Escolher(DateTimeOffset agora, PrimeiroDiaPermitido primeiroDia,
        TrabalhoDasBancas trabalho, IReadOnlyList<BancaParaEntrevista> bancas,
        Dictionary<Guid, EntrevistaEscolhida?>? horarios = null)
    {
        List<MotivoDaEsperaPorEntrevista> motivos = [];
        DateTimeOffset desde = agora > primeiroDia.Inicio ? agora : primeiroDia.Inicio;
        if (trabalho.DuracaoDaEntrevista is null) { motivos.Add(MotivoDaEsperaPorEntrevista.SemDuracaoNaAnalise); }
        if (!bancas.Any(b => CompletaEmAlgumInstante(b, desde))) { motivos.Add(MotivoDaEsperaPorEntrevista.SemBancaCompleta); }
        if (trabalho.DuracaoDaEntrevista is not TimeSpan duracao) { return new(null, motivos); }
        List<EntrevistaEscolhida> candidatas = bancas.Select(b => HorarioDisponivel(b, agora, primeiroDia, trabalho, duracao, horarios))
            .OfType<EntrevistaEscolhida>().ToList();
        if (candidatas.Count == 0) { motivos.Add(MotivoDaEsperaPorEntrevista.SemHorarioLivre); return new(null, motivos); }
        return new(Desempatar(candidatas, bancas), []);
    }

    private static bool CompletaEmAlgumInstante(BancaParaEntrevista banca, DateTimeOffset inicio) =>
        banca.Composicao.LimitesApos(inicio).Prepend(inicio)
            .Any(ponto => banca.Composicao.ProntaParaReceberConvocados(banca.Declarada, ponto));

    private static EntrevistaEscolhida? HorarioDisponivel(BancaParaEntrevista banca, DateTimeOffset agora,
        PrimeiroDiaPermitido primeiroDia, TrabalhoDasBancas trabalho, TimeSpan duracao,
        Dictionary<Guid, EntrevistaEscolhida?>? horarios)
    {
        if (horarios is not null && horarios.TryGetValue(banca.Id, out EntrevistaEscolhida? guardada)) { return guardada; }
        EntrevistaEscolhida? escolhida = PrimeiroHorario(banca, agora, primeiroDia, trabalho, duracao);
        if (horarios is not null) { horarios[banca.Id] = escolhida; }
        return escolhida;
    }

    private static EntrevistaEscolhida? PrimeiroHorario(BancaParaEntrevista banca, DateTimeOffset agora,
        PrimeiroDiaPermitido primeiroDia, TrabalhoDasBancas trabalho, TimeSpan duracao)
    {
        if (!trabalho.PeriodosPorBanca.TryGetValue(banca.Id, out IReadOnlyList<PeriodoDeTrabalho>? periodos)) { return null; }
        foreach (PeriodoDeTrabalho periodo in periodos.OrderBy(static p => p.Inicio))
        {
            EntrevistaEscolhida? escolhida = NoPeriodo(banca, agora, primeiroDia, periodo, duracao);
            if (escolhida is not null) { return escolhida; }
        }
        return null;
    }

    private static EntrevistaEscolhida? NoPeriodo(BancaParaEntrevista banca, DateTimeOffset agora,
        PrimeiroDiaPermitido primeiroDia, PeriodoDeTrabalho periodo, TimeSpan duracao)
    {
        DateTimeOffset inicio = new[] { MinutoSeguinte(agora), periodo.Inicio, primeiroDia.Inicio }.Max();
        IEnumerable<DateTimeOffset> pontos = banca.Composicao.LimitesApos(inicio)
            .Concat(banca.SessoesOcupadas.Select(static s => s.Fim)).Prepend(inicio)
            .Select(Arredondar).Where(p => p >= inicio && p < periodo.Fim).Distinct().Order();
        foreach (DateTimeOffset ponto in pontos)
        {
            DateTimeOffset fim = ponto.Add(duracao);
            if (fim <= periodo.Fim && Livre(banca, ponto, fim) && CompletaDurante(banca.Composicao, banca.Declarada, ponto, fim)) { return new(banca.Id, ponto, fim); }
        }
        return null;
    }

    private static bool Livre(BancaParaEntrevista banca, DateTimeOffset inicio, DateTimeOffset fim) =>
        banca.SessoesOcupadas.All(s => s.Fim <= inicio || s.Inicio >= fim);

    internal static bool CompletaDurante(ComposicaoDaBanca composicao, ComposicaoDeclarada? declarada, DateTimeOffset inicio, DateTimeOffset fim) =>
        PrimeiraFaltaDurante(composicao, declarada, inicio, fim) is null;

    internal static FaltaNaBanca? PrimeiraFaltaDurante(ComposicaoDaBanca composicao, ComposicaoDeclarada? declarada,
        DateTimeOffset inicio, DateTimeOffset fim) =>
        composicao.LimitesApos(inicio).Where(p => p < fim).Prepend(inicio).Append(fim)
            .Select(p => composicao.OQueFaltaParaReceber(declarada, p)).FirstOrDefault(static falta => falta is not null);

    internal static IReadOnlyList<MotivoParaRemarcarEntrevista> MotivosParaRemarcar(
        SessaoAgendada sessao, PrimeiroDiaPermitido primeiroDia, ComposicaoDaBanca composicao, ComposicaoDeclarada? declarada)
    {
        List<MotivoParaRemarcarEntrevista> motivos = [];
        if (!CompletaDurante(composicao, declarada, sessao.IniciaEm, sessao.TerminaEm))
            motivos.Add(MotivoParaRemarcarEntrevista.BancaIncompleta);
        if (sessao.PrecisaRemarcar(primeiroDia)) motivos.Add(MotivoParaRemarcarEntrevista.EnvioProrrogado);
        return motivos;
    }

    private static DateTimeOffset Arredondar(DateTimeOffset instante)
    {
        long resto = instante.Ticks % TimeSpan.TicksPerMinute;
        return resto == 0 ? instante : instante.AddTicks(TimeSpan.TicksPerMinute - resto);
    }

    private static DateTimeOffset MinutoSeguinte(DateTimeOffset instante) =>
        instante.AddTicks(TimeSpan.TicksPerMinute - (instante.Ticks % TimeSpan.TicksPerMinute));

    private static EntrevistaEscolhida Desempatar(List<EntrevistaEscolhida> candidatas, IReadOnlyList<BancaParaEntrevista> bancas)
    {
        DateTimeOffset inicio = candidatas.Min(static c => c.Inicio);
        HashSet<Guid> prontas = candidatas.Where(c => c.Inicio == inicio).Select(static c => c.BancaId).ToHashSet();
        Guid id = EscolhaDaBanca.Escolher(bancas.Select(static b => b.Id).ToArray(), prontas,
            bancas.ToDictionary(static b => b.Id, static b => b.PessoasDaChamada))!.Value;
        return candidatas.First(c => c.BancaId == id);
    }
}
