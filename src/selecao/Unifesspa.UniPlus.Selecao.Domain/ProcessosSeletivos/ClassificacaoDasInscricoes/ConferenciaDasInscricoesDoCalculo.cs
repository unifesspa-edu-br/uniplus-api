namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Classifica o processo ou aponta, de uma vez, todas as inscrições que impedem a classificação e por quê.</summary>
public static class ConferenciaDasInscricoesDoCalculo
{
    /// <param name="inscricoes">Todas as que participam da classificação.</param>
    /// <param name="notas">O resultado da conferência das notas dessas mesmas inscrições.</param>
    /// <exception cref="InvalidOperationException">A versão publicada não tem cálculo: quem chama confere a configuração antes.</exception>
    public static InscricoesConferidasParaOCalculo Conferir(
        ConfiguracaoPublicada configuracao, IReadOnlyList<DadosDaInscricaoNoCalculo> inscricoes, ResultadoDaConferenciaDasNotas notas)
    {
        ArgumentNullException.ThrowIfNull(configuracao);
        ArgumentNullException.ThrowIfNull(inscricoes);
        (IReadOnlyList<PessoaNoCalculo> pessoas, PendenciasDasNotas? dasNotas) = Separar(notas);
        Dictionary<Guid, DadosDaInscricaoNoCalculo> porId = inscricoes.ToDictionary(static inscricao => inscricao.InscricaoId);
        List<Falta> faltas = [.. SemModalidade(inscricoes), .. DasNotas(dasNotas, porId)];
        RegrasDaClassificacaoDoProcesso regras = RegrasDaClassificacaoDoProcesso.Da(configuracao.Avaliacao, configuracao.Vagas);
        ResultadoDaClassificacao? resultado = faltas.Count == 0 && regras.PreencheTodasAsOpcoes
            ? ClassificacaoDoProcesso.Calcular(regras, pessoas) : ClassificacaoDoProcesso.ProcurarImpedimento(regras, pessoas);
        if (resultado is ClassificacaoCalculada calculada) return new([], calculada);
        if (resultado is ClassificacaoImpedida impedida) faltas.AddRange(DoCalculo(impedida, faltas, porId));
        return new(EmOrdem(faltas, configuracao.Vagas, porId), null);
    }

    private static (IReadOnlyList<PessoaNoCalculo> Pessoas, PendenciasDasNotas? Pendencias) Separar(ResultadoDaConferenciaDasNotas notas) => notas switch
    {
        NotasCompletas completas => (completas.Pessoas, null),
        NotasComPendencias pendentes => (pendentes.PessoasSemPendencia, pendentes.Pendencias),
        _ => throw new ArgumentOutOfRangeException(nameof(notas)),
    };

    // Sem modalidade a pessoa não disputa vaga nenhuma do curso, nem a de ampla concorrência, e o cálculo a deixaria de fora em silêncio.
    private static IEnumerable<Falta> SemModalidade(IReadOnlyList<DadosDaInscricaoNoCalculo> inscricoes) =>
        from inscricao in inscricoes
        from curso in inscricao.OfertasEscolhidas()
        where !inscricao.ModalidadesPorOferta.TryGetValue(curso, out IReadOnlySet<string>? modalidades) || modalidades.Count == 0
        select new Falta(CausaDaPendenciaDoCalculo.SemModalidade, inscricao.InscricaoId, curso, null);

    private static IEnumerable<Falta> DasNotas(PendenciasDasNotas? notas, Dictionary<Guid, DadosDaInscricaoNoCalculo> porId) => notas is null ? [] :
    [
        .. notas.ConflitosSemDecisao.Select(static item => new Falta(CausaDaPendenciaDoCalculo.ConflitoDoInep, item.InscricaoId, item.OfertaCursoOrigemId, item.Edicao)),
        .. from item in notas.ConsultasIncompletas
           from curso in porId[item.InscricaoId].OfertasEscolhidas()
           select new Falta(CausaDaPendenciaDoCalculo.ConsultaAoInepIncompleta, item.InscricaoId, curso, item.Edicao),
        .. notas.NotasAusentes.Select(static item => new Falta(CausaDaPendenciaDoCalculo.NotaAusente, item.InscricaoId, item.OfertaCursoOrigemId, item.Edicao)),
        .. notas.NotasDivergentes.Select(static item => new Falta(CausaDaPendenciaDoCalculo.NotaDivergente, item.InscricaoId, item.OfertaCursoOrigemId, item.Edicao)),
        .. notas.CursosSemLinhaConcorrente.Select(static item => new Falta(CausaDaPendenciaDoCalculo.LinhasDoInepEliminadas, item.InscricaoId, item.OfertaCursoOrigemId, item.Edicao)),
    ];

    // No curso escolhido por quem tem pendência, o empate pode deixar de existir quando ela for resolvida: a falta ali ainda não é certa.
    private static Falta[] DoCalculo(ClassificacaoImpedida impedida, List<Falta> anteriores, Dictionary<Guid, DadosDaInscricaoNoCalculo> porId)
    {
        HashSet<Guid> incertos = [.. anteriores.Select(static falta => falta.InscricaoId).Concat(impedida.NotasAusentes.Select(static nota => nota.InscricaoId))
            .SelectMany(id => porId[id].OfertasEscolhidas())];
        return
        [
            .. impedida.NotasAusentes.Select(static item => new Falta(CausaDaPendenciaDoCalculo.NotaAusente, item.InscricaoId, item.OfertaCursoOrigemId, null)),
            .. from desempate in impedida.Desempates
               where !incertos.Contains(desempate.OfertaCursoOrigemId)
               from inscricao in desempate.Faltas.Select(static dado => dado.InscricaoId).Distinct()
               select new Falta(CausaDaPendenciaDoCalculo.DadoDeDesempateAusente, inscricao, desempate.OfertaCursoOrigemId, null),
            .. from inscricao in impedida.SemCursoDaListaDeEspera
               from curso in porId[inscricao].OfertasEscolhidas()
               select new Falta(CausaDaPendenciaDoCalculo.SemCursoDaListaDeEspera, inscricao, curso, null),
        ];
    }

    private static PendenciaDoCalculo[] EmOrdem(List<Falta> faltas, VagasDeclaradas vagas, Dictionary<Guid, DadosDaInscricaoNoCalculo> porId)
    {
        Dictionary<Guid, int> ordemDoCurso = vagas.DistribuicaoVagas.Select(static (oferta, indice) => (oferta.OfertaCursoOrigemId, indice))
            .ToDictionary(static par => par.OfertaCursoOrigemId, static par => par.indice);
        return [.. faltas.Select(falta => new PendenciaDoCalculo(falta.Causa, falta.InscricaoId, porId[falta.InscricaoId].NumeroInscricao, falta.Curso,
                porId[falta.InscricaoId].Opcoes.Primeira == falta.Curso ? 1 : 2, falta.Edicao))
            .OrderBy(static item => item.Causa).ThenBy(item => ordemDoCurso.GetValueOrDefault(item.OfertaCursoOrigemId, int.MaxValue))
            .ThenBy(static item => item.Edicao?.Ano).ThenBy(static item => item.NumeroInscricao, StringComparer.Ordinal)];
    }

    private sealed record Falta(CausaDaPendenciaDoCalculo Causa, Guid InscricaoId, Guid Curso, EdicaoDoEnemDaNota? Edicao);
}
