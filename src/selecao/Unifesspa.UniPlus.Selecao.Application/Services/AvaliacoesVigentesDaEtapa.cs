namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Domain.Enums;
using Domain.Interfaces;
using Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;
using Domain.Services;
using Domain.ValueObjects;

using Unifesspa.UniPlus.Regras.Services;

/// <param name="CursosSemLinhaConcorrente">Os cursos em que o edital elimina todas as linhas divergentes do arquivo do INEP. A avaliação deles só registra a eliminação e não recebe nota de recurso.</param>
/// <param name="CursosAguardandoDecisao">Os cursos em que a banca ainda precisa decidir o conflito, mesmo quando há nota de recurso.</param>
/// <param name="ConflitosPorAno">Os conflitos do retorno do INEP lidos em cada edição; a edição sem conflito vigente não aparece.</param>
public sealed record AvaliacoesVigentesLidas(IReadOnlyList<AvaliacaoVigente> Avaliacoes, IReadOnlyList<PendenciaNoCurso> CursosSemLinhaConcorrente,
    IReadOnlyDictionary<int, IReadOnlyList<ConflitoDoRetornoDoInep>> ConflitosPorAno, IReadOnlyList<PendenciaNoCurso> CursosAguardandoDecisao);

public sealed class AvaliacoesVigentesDaEtapa(
    IAvaliacoesDaEtapaReader avaliacoes, ILeitorDosConflitosDoRetornoDoInep conflitos)
{
    // Quem chama lê sob a trava do processo, que a importação das notas pede com exclusividade e por isso espera, ou no mesmo
    // instante do banco.
    // Assim, os leitores de avaliações e de conflitos enxergam a mesma importação vigente.
    public async Task<AvaliacoesVigentesLidas> ListarAsync(
        ConfiguracaoPublicada configuracao, Guid processoSeletivoId, Guid etapaProcessoId,
        IReadOnlyCollection<Guid> inscricaoIds, CancellationToken cancellationToken = default)
    {
        AvaliacoesDaEtapaLidas lidas = await avaliacoes.ListarAsync(etapaProcessoId, inscricaoIds, cancellationToken).ConfigureAwait(false);
        Dictionary<int, IReadOnlyList<ConflitoDoRetornoDoInep>> conflitosPorAno = await LerConflitosAsync(processoSeletivoId, etapaProcessoId, lidas.Conflitos, cancellationToken).ConfigureAwait(false);
        CursoComConflito[] cursos = [.. lidas.Conflitos.GroupBy(static chave => chave.Edicao).SelectMany(grupo => CursosDaEdicao(
            conflitosPorAno[grupo.Key.Ano], grupo, LinhasQueConcorremNoCurso.De(configuracao, etapaProcessoId, grupo.Key.Ano)))];
        // A linha eliminada também sai apurada: o cálculo aplica as mesmas regras, elimina a pessoa no curso e registra as notas e a causa.
        IEnumerable<AvaliacaoVigente> dosConflitos = cursos.Where(static curso => curso.Linha.NumeroDaLinha is not null || curso.Linha.Destino == DestinoDaLinhaNoCurso.AguardaDecisao).Select(Criar);
        IEnumerable<PendenciaNoCurso> semLinha = cursos.Where(static curso => curso.Linha.Destino == DestinoDaLinhaNoCurso.NenhumaConcorre)
            .Select(static curso => new PendenciaNoCurso(curso.Conflito.Inscricao.Id, curso.CursoId, curso.Edicao));
        PendenciaNoCurso[] aguardando = [.. cursos.Where(static curso => curso.Linha.Destino == DestinoDaLinhaNoCurso.AguardaDecisao)
            .Select(static curso => new PendenciaNoCurso(curso.Conflito.Inscricao.Id, curso.CursoId, curso.Edicao))];
        (IReadOnlyList<AvaliacaoVigente> Avaliacoes, IReadOnlyList<PendenciaNoCurso> Pendencias) escolhidas = lidas.AplicarPrecedenciaDoRecurso(dosConflitos, semLinha);
        return new(EmOrdem(escolhidas.Avaliacoes), escolhidas.Pendencias, conflitosPorAno, aguardando);
    }

    private static AvaliacaoVigente[] EmOrdem(IEnumerable<AvaliacaoVigente> avaliacoes) =>
        [.. avaliacoes.OrderBy(static a => a.InscricaoId).ThenBy(static a => a.OfertaCursoId)
            .ThenBy(static a => a.Edicao.Ano).ThenBy(static a => a.Edicao.Codigo, StringComparer.Ordinal)];

    // A leitura abrange o processo na edição; quem chama filtra pelas inscrições.
    private async Task<Dictionary<int, IReadOnlyList<ConflitoDoRetornoDoInep>>> LerConflitosAsync(
        Guid processoSeletivoId, Guid etapaProcessoId, IReadOnlyList<ConflitoDaInscricao> chaves, CancellationToken cancellationToken)
    {
        Dictionary<int, IReadOnlyList<ConflitoDoRetornoDoInep>> porAno = [];
        foreach (EdicaoDoEnemDaNota edicao in chaves.Select(static chave => chave.Edicao).Distinct())
            porAno[edicao.Ano] = await conflitos.ListarAsync(processoSeletivoId, etapaProcessoId, edicao.Codigo, cancellationToken).ConfigureAwait(false);
        return porAno;
    }

    private static CursoComConflito[] CursosDaEdicao(IReadOnlyList<ConflitoDoRetornoDoInep> encontrados,
        IGrouping<EdicaoDoEnemDaNota, ConflitoDaInscricao> grupo, LinhasQueConcorremNoCurso apuracao)
    {
        HashSet<Guid> ids = grupo.Select(static chave => chave.InscricaoId).ToHashSet();
        return [.. from encontrado in encontrados
                   where encontrado.Vigente && ids.Contains(encontrado.Inscricao.Id)
                   let conflito = apuracao.Completar(encontrado)
                   from curso in conflito.CursosAtuais
                   select new CursoComConflito(conflito, curso, grupo.Key, apuracao.LinhaQueVale(conflito, curso))];
    }

    private static AvaliacaoVigente Criar(CursoComConflito curso)
    {
        LinhaDoConflito linha = curso.Conflito.Linhas.First(l => curso.Linha.NumeroDaLinha is int numero
            ? l.NumeroDaLinha == numero : l.Avaliacoes.Any(a => a.OfertaCursoId == curso.CursoId));
        AvaliacaoDaLinhaDoConflito avaliacao = linha.Avaliacoes.First(a => a.OfertaCursoId == curso.CursoId);
        if (curso.Linha.Destino == DestinoDaLinhaNoCurso.AguardaDecisao)
            return new(curso.Conflito.Inscricao.Id, curso.CursoId, avaliacao.GrupoAreaEnemCodigo, curso.Edicao, SituacaoDaAvaliacao.EmConflito, null, []);
        AreaDaAvaliacao[] areas = [.. AreaDoEnem.Todas.SelectMany(codigo => linha.Notas
            .Where(n => n.AreaCodigo == codigo).Select(static n => new AreaDaAvaliacao(n.AreaCodigo, n.Nota, n.Situacao)))];
        return new(curso.Conflito.Inscricao.Id, curso.CursoId, avaliacao.GrupoAreaEnemCodigo, curso.Edicao, SituacaoDaAvaliacao.Apurada,
            new MediaPonderada(avaliacao.SomaPonderada, avaliacao.SomaDosPesos), areas);
    }

    private sealed record CursoComConflito(ConflitoDoRetornoDoInep Conflito, Guid CursoId, EdicaoDoEnemDaNota Edicao, LinhaQueValeNoCurso Linha);
}
