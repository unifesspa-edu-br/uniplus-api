namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.OrdemDosCandidatos;

/// <summary>A oferta não pode ser ordenada: pessoas empatadas não têm o dado que o critério de desempate compara.</summary>
public sealed record DesempateImpedido(Guid OfertaCursoOrigemId, IReadOnlyList<DadoAusenteNoDesempate> Faltas);
