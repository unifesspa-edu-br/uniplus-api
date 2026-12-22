namespace Unifesspa.UniPlus.Selecao.Contracts;

/// <summary>Uma inscrição enviada e os cursos que a pessoa escolheu nela. Não leva dado pessoal.</summary>
/// <param name="Id">A inscrição.</param>
/// <param name="OfertasEscolhidas">1ª e 2ª opção e curso da lista de espera.</param>
public sealed record InscricaoAConvocar(Guid Id, IReadOnlySet<Guid> OfertasEscolhidas);
