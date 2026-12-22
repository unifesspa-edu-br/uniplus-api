namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.OcupacaoDasVagas;

/// <summary>A classificação de uma oferta de curso.</summary>
/// <param name="Participacoes">Por posição e, depois, as pessoas eliminadas por número de inscrição.</param>
/// <param name="Vagas">Na ordem em que as modalidades são ocupadas.</param>
/// <param name="Preenchidas">As vagas ocupadas por quem tem o curso como 1ª opção.</param>
/// <param name="Disputa">A disputa que interrompeu a ocupação; nula quando ela chegou ao fim.</param>
public sealed record ClassificacaoDaOferta(
    Guid OfertaCursoOrigemId,
    IReadOnlyList<ParticipacaoNaClassificacao> Participacoes,
    IReadOnlyList<VagasDaModalidadeNoCalculo> Vagas,
    IReadOnlyList<VagaPreenchida> Preenchidas,
    VagasEmDisputa? Disputa);
