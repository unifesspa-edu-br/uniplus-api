namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Domain.Enums;
using Domain.Interfaces;
using Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;
using Domain.Services;
using Domain.ValueObjects;

using Unifesspa.UniPlus.Regras.Services;

/// <param name="CursosSemLinhaConcorrente">Os cursos em que o edital elimina todas as linhas divergentes do arquivo do INEP: não têm avaliação.</param>
public sealed record AvaliacoesVigentesLidas(IReadOnlyList<AvaliacaoVigente> Avaliacoes, IReadOnlyList<PendenciaNoCurso> CursosSemLinhaConcorrente);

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
        List<CursoComConflito> cursos = [];
        foreach (IGrouping<string, ConflitoDaInscricao> grupo in lidas.Conflitos.GroupBy(static chave => chave.Edicao.Codigo, StringComparer.Ordinal))
            cursos.AddRange(await LerDaEdicaoAsync(configuracao, processoSeletivoId, etapaProcessoId, grupo, cancellationToken).ConfigureAwait(false));
        IEnumerable<AvaliacaoVigente> dosConflitos = cursos.Where(static curso => curso.Linha.Destino is DestinoDaLinhaNoCurso.Vale or DestinoDaLinhaNoCurso.AguardaDecisao).Select(Criar);
        return new(EmOrdem(lidas.Apuradas.Concat(dosConflitos)), [.. cursos.Where(static curso => curso.Linha.Destino == DestinoDaLinhaNoCurso.NenhumaConcorre)
            .Select(static curso => new PendenciaNoCurso(curso.Conflito.Inscricao.Id, curso.CursoId, curso.Edicao))]);
    }

    private static AvaliacaoVigente[] EmOrdem(IEnumerable<AvaliacaoVigente> avaliacoes) =>
        [.. avaliacoes.OrderBy(static a => a.InscricaoId).ThenBy(static a => a.OfertaCursoId)
            .ThenBy(static a => a.Edicao.Ano).ThenBy(static a => a.Edicao.Codigo, StringComparer.Ordinal)];

    private async Task<IReadOnlyList<CursoComConflito>> LerDaEdicaoAsync(
        ConfiguracaoPublicada configuracao, Guid processoSeletivoId, Guid etapaProcessoId,
        IGrouping<string, ConflitoDaInscricao> grupo, CancellationToken cancellationToken)
    {
        EdicaoDoEnemDaNota edicao = EdicaoDoEnemDaNota.De(grupo.Key);
        HashSet<Guid> ids = grupo.Select(static chave => chave.InscricaoId).ToHashSet();
        // A leitura abrange o processo na edição; os identificadores filtram o resultado.
        IReadOnlyList<ConflitoDoRetornoDoInep> encontrados = await conflitos.ListarAsync(processoSeletivoId, etapaProcessoId, grupo.Key, cancellationToken).ConfigureAwait(false);
        LinhasQueConcorremNoCurso apuracao = LinhasQueConcorremNoCurso.De(configuracao, etapaProcessoId, edicao.Ano);
        return [.. from encontrado in encontrados
                   where encontrado.Vigente && ids.Contains(encontrado.Inscricao.Id)
                   let conflito = apuracao.Completar(encontrado)
                   from curso in conflito.CursosAtuais
                   select new CursoComConflito(conflito, curso, edicao, apuracao.LinhaQueVale(conflito, curso))];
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
