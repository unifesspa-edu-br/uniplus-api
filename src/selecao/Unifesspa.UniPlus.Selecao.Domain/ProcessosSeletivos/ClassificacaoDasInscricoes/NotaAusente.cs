namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;

using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>A pessoa não tem nota na oferta, e nenhuma regra a elimina.</summary>
/// <param name="Edicao">A edição em que o INEP devolveu resultado e falta a nota; nula quando a pessoa não tem nota em edição alguma.</param>
public sealed record NotaAusente(Guid InscricaoId, Guid OfertaCursoOrigemId, EdicaoDoEnemDaNota? Edicao = null);
