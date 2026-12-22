namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;

/// <summary>A pessoa não tem nota na oferta, e nenhuma regra a elimina.</summary>
public sealed record NotaAusente(Guid InscricaoId, Guid OfertaCursoOrigemId);
