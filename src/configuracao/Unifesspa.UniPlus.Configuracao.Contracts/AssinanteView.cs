namespace Unifesspa.UniPlus.Configuracao.Contracts;

/// <summary>
/// A pessoa cadastrada para assinar, como o <see cref="IAssinanteReader"/> a entrega a outros módulos (ADR-0193).
/// Não traz CPF nem contato.
/// </summary>
/// <param name="Codigo">O identificador da conta autenticada (<c>sub</c>) vinculada no primeiro aceite.</param>
/// <param name="Nome">O nome cadastrado pela gestão.</param>
/// <param name="UnidadeId">A unidade a que a pessoa pertence.</param>
/// <param name="Ativo">O cadastro está ativo.</param>
/// <param name="AceiteVigente">A pessoa está ativa e confirmou a revisão atual do aceite.</param>
public sealed record AssinanteView(string Codigo, string Nome, Guid UnidadeId, bool Ativo, bool AceiteVigente);
