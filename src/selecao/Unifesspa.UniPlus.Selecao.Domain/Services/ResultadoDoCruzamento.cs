namespace Unifesspa.UniPlus.Selecao.Domain.Services;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Uma inscrição que casou com exatamente uma linha distinta do arquivo.</summary>
public sealed record InscritoComNota(
    Guid InscricaoId,
    string NumeroDeInscricaoNoEnem,
    IReadOnlyList<ResultadoDaAreaNoRetorno> Areas);

/// <summary>Uma inscrição com mais de uma linha diferente no arquivo, e quais são.</summary>
public sealed record ConflitoDeLinhas(Guid InscricaoId, IReadOnlyList<LinhaEmConflito> Linhas)
{
    public IReadOnlyList<int> NumerosDasLinhas => [.. Linhas.Select(static linha => linha.NumeroDaLinha)];
}

/// <summary>Uma linha do arquivo cujo CPF não é de nenhuma inscrição: o número da linha, o CPF já mascarado, o nome e o sexo que o arquivo traz.</summary>
public sealed record LinhaSemInscritoNoCruzamento(int NumeroDaLinha, string CpfMascarado, string? Nome, string? Sexo);

/// <summary>
/// O que o cruzamento do arquivo com as inscrições da edição produziu. Cada inscrição da edição
/// presente cai em um destes grupos, e cada linha do arquivo em no máximo um.
/// </summary>
public sealed record ResultadoDoCruzamento(
    IReadOnlyList<InscritoComNota> ComNota,
    IReadOnlyList<LinhaSemInscritoNoCruzamento> LinhasSemInscrito,
    IReadOnlyList<ConflitoDeLinhas> Conflitos)
{
    internal void ConferirLinhas(int totalDeLinhas)
    {
        int linhasExplicadas = ComNota.Count + LinhasSemInscrito.Count + Conflitos.Sum(static c => c.NumerosDasLinhas.Count);
        if (totalDeLinhas < linhasExplicadas)
        {
            throw new ArgumentException("O total de linhas é menor que o das linhas que o cruzamento explica.", nameof(totalDeLinhas));
        }
    }

    internal void ConferirAvaliacoes(IReadOnlyList<AvaliacaoApurada> avaliacoes)
    {
        Dictionary<Guid, SituacaoDaAvaliacao> esperada = SituacoesEsperadas();
        foreach (AvaliacaoApurada avaliacao in avaliacoes)
        {
            if (!esperada.TryGetValue(avaliacao.InscricaoId, out SituacaoDaAvaliacao situacao) || situacao != avaliacao.Situacao)
            {
                throw new ArgumentException("Toda avaliação deve ser de uma inscrição do cruzamento, com a situação que ele deu a ela.", nameof(avaliacoes));
            }
        }
    }

    internal void ConferirAvaliacoesDasLinhas(IReadOnlyList<AvaliacaoDaLinhaEmConflito> avaliacoes, IReadOnlyList<AvaliacaoApurada> avaliacoesDaInscricao)
    {
        HashSet<(Guid InscricaoId, int NumeroDaLinha)> linhas = Conflitos
            .SelectMany(c => c.Linhas.Select(l => (c.InscricaoId, l.NumeroDaLinha))).ToHashSet();
        HashSet<(Guid InscricaoId, int NumeroDaLinha, Guid OfertaCursoId)> avaliadas = [];
        foreach (AvaliacaoDaLinhaEmConflito avaliacao in avaliacoes)
        {
            if (!linhas.Contains((avaliacao.InscricaoId, avaliacao.NumeroDaLinha)) ||
                !avaliadas.Add((avaliacao.InscricaoId, avaliacao.NumeroDaLinha, avaliacao.OfertaCursoId)))
            {
                throw new ArgumentException("Cada avaliação deve pertencer a uma linha em conflito e ser única por curso.", nameof(avaliacoes));
            }
        }
        ConferirCursosDasLinhas(avaliacoes, avaliacoesDaInscricao);
    }

    private void ConferirCursosDasLinhas(IReadOnlyList<AvaliacaoDaLinhaEmConflito> avaliacoes, IReadOnlyList<AvaliacaoApurada> avaliacoesDaInscricao)
    {
        foreach (ConflitoDeLinhas conflito in Conflitos)
        {
            HashSet<Guid> cursos = avaliacoesDaInscricao.Where(a => a.InscricaoId == conflito.InscricaoId && a.Situacao == SituacaoDaAvaliacao.EmConflito)
                .Select(a => a.OfertaCursoId).ToHashSet();
            foreach (LinhaEmConflito linha in conflito.Linhas)
            {
                IEnumerable<Guid> cursosDaLinha = avaliacoes.Where(a => a.InscricaoId == conflito.InscricaoId && a.NumeroDaLinha == linha.NumeroDaLinha)
                    .Select(a => a.OfertaCursoId);
                if (!cursos.SetEquals(cursosDaLinha))
                {
                    throw new ArgumentException("As avaliações das linhas do conflito devem cobrir os mesmos cursos da inscrição.", nameof(avaliacoes));
                }
            }
        }
    }

    private Dictionary<Guid, SituacaoDaAvaliacao> SituacoesEsperadas()
    {
        Dictionary<Guid, SituacaoDaAvaliacao> esperada = [];
        foreach (InscritoComNota inscrito in ComNota)
        {
            esperada[inscrito.InscricaoId] = SituacaoDaAvaliacao.Apurada;
        }
        foreach (ConflitoDeLinhas conflito in Conflitos)
        {
            esperada[conflito.InscricaoId] = SituacaoDaAvaliacao.EmConflito;
        }
        return esperada;
    }
}
