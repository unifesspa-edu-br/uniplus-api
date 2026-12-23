namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Domain.Enums;
using Domain.Interfaces;
using Domain.Services;
using Domain.ValueObjects;

using Unifesspa.UniPlus.Regras.Services;

public sealed class AvaliacoesVigentesDaEtapa(
    IAvaliacoesDaEtapaReader avaliacoes, ILeitorDosConflitosDoRetornoDoInep conflitos)
{
    // Quem chama lê sob a trava do processo, que a importação das notas pede com exclusividade e por isso espera, ou no mesmo
    // instante do banco.
    // Assim, os leitores de avaliações e de conflitos enxergam a mesma importação vigente.
    public async Task<IReadOnlyList<AvaliacaoVigente>> ListarAsync(
        ConfiguracaoPublicada configuracao, Guid processoSeletivoId, Guid etapaProcessoId,
        IReadOnlyCollection<Guid> inscricaoIds, CancellationToken cancellationToken = default)
    {
        AvaliacoesDaEtapaLidas lidas = await avaliacoes.ListarAsync(etapaProcessoId, inscricaoIds, cancellationToken).ConfigureAwait(false);
        List<AvaliacaoVigente> resultado = [.. lidas.Apuradas];
        foreach (IGrouping<string, ConflitoDaInscricao> grupo in lidas.Conflitos.GroupBy(static chave => chave.Edicao.Codigo, StringComparer.Ordinal))
            resultado.AddRange(await MontarDaEdicaoAsync(configuracao, processoSeletivoId, etapaProcessoId, grupo, cancellationToken).ConfigureAwait(false));
        return [.. resultado.OrderBy(static a => a.InscricaoId).ThenBy(static a => a.OfertaCursoId)
            .ThenBy(static a => a.Edicao.Ano).ThenBy(static a => a.Edicao.Codigo, StringComparer.Ordinal)];
    }

    private async Task<IReadOnlyList<AvaliacaoVigente>> MontarDaEdicaoAsync(
        ConfiguracaoPublicada configuracao, Guid processoSeletivoId, Guid etapaProcessoId,
        IGrouping<string, ConflitoDaInscricao> grupo, CancellationToken cancellationToken)
    {
        EdicaoDoEnemDaNota edicao = EdicaoDoEnemDaNota.De(grupo.Key);
        HashSet<Guid> ids = grupo.Select(static chave => chave.InscricaoId).ToHashSet();
        // A leitura abrange o processo na edição; os identificadores filtram o resultado.
        IReadOnlyList<ConflitoDoRetornoDoInep> encontrados = await conflitos.ListarAsync(processoSeletivoId, etapaProcessoId, grupo.Key, cancellationToken).ConfigureAwait(false);
        LinhasQueConcorremNoCurso apuracao = LinhasQueConcorremNoCurso.De(configuracao, etapaProcessoId, edicao.Ano);
        return [.. encontrados.Where(c => c.Vigente && ids.Contains(c.Inscricao.Id))
            .SelectMany(c => Montar(apuracao.Completar(c), apuracao, edicao))];
    }

    private static IEnumerable<AvaliacaoVigente> Montar(
        ConflitoDoRetornoDoInep conflito, LinhasQueConcorremNoCurso apuracao, EdicaoDoEnemDaNota edicao)
    {
        foreach (Guid curso in conflito.CursosAtuais)
        {
            LinhaQueValeNoCurso escolha = apuracao.LinhaQueVale(conflito, curso);
            if (escolha.Destino == DestinoDaLinhaNoCurso.SemLinha) continue;
            LinhaDoConflito linha = escolha.NumeroDaLinha is int numero
                ? conflito.Linhas.First(l => l.NumeroDaLinha == numero)
                : conflito.Linhas.First(l => l.Avaliacoes.Any(a => a.OfertaCursoId == curso));
            AvaliacaoDaLinhaDoConflito avaliacao = linha.Avaliacoes.First(a => a.OfertaCursoId == curso);
            yield return Criar(conflito.Inscricao.Id, curso, edicao, escolha.Destino, linha, avaliacao);
        }
    }

    private static AvaliacaoVigente Criar(Guid inscricao, Guid curso, EdicaoDoEnemDaNota edicao,
        DestinoDaLinhaNoCurso destino, LinhaDoConflito linha, AvaliacaoDaLinhaDoConflito avaliacao)
    {
        if (destino == DestinoDaLinhaNoCurso.AguardaDecisao)
            return new(inscricao, curso, avaliacao.GrupoAreaEnemCodigo, edicao, SituacaoDaAvaliacao.EmConflito, null, []);
        AreaDaAvaliacao[] areas = [.. AreaDoEnem.Todas.SelectMany(codigo => linha.Notas
            .Where(n => n.AreaCodigo == codigo).Select(static n => new AreaDaAvaliacao(n.AreaCodigo, n.Nota, n.Situacao)))];
        return new(inscricao, curso, avaliacao.GrupoAreaEnemCodigo, edicao, SituacaoDaAvaliacao.Apurada,
            new MediaPonderada(avaliacao.SomaPonderada, avaliacao.SomaDosPesos), areas);
    }
}
