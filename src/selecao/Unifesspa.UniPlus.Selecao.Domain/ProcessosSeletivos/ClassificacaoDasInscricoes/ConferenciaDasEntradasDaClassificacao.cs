namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;

/// <summary>Aponta, antes do cálculo, a inscrição que ele classificaria errado sem que ninguém percebesse.</summary>
internal static class ConferenciaDasEntradasDaClassificacao
{
    /// <summary>
    /// As inscrições sem modalidade em alguma das opções de curso que escolheram. Sem modalidade a pessoa não disputa vaga
    /// nenhuma da oferta, nem a de ampla concorrência, e o cálculo a deixaria de fora em silêncio.
    /// </summary>
    internal static IReadOnlyList<Guid> InscricoesSemModalidade(IReadOnlyList<DadosDaInscricaoNoCalculo> inscricoes) =>
        [.. inscricoes.Where(static inscricao => OfertasEscolhidas(inscricao).Any(oferta =>
            !inscricao.ModalidadesPorOferta.TryGetValue(oferta, out IReadOnlySet<string>? modalidades) || modalidades.Count == 0))
            .Select(static inscricao => inscricao.InscricaoId)];

    private static IEnumerable<Guid> OfertasEscolhidas(DadosDaInscricaoNoCalculo inscricao) =>
        new[] { inscricao.Opcoes.Primeira, inscricao.Opcoes.Segunda }.OfType<Guid>();
}
