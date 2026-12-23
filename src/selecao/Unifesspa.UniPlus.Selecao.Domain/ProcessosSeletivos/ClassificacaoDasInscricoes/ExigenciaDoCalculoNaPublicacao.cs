namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;

using Unifesspa.UniPlus.Kernel.Results;

/// <summary>Se a publicação de um item do edital exige o cálculo da classificação feito pelo sistema.</summary>
/// <param name="CalculoExigido">
/// Falso quando o item não decide a classificação e quando o sistema não calcula a classificação que o edital declara.
/// </param>
/// <param name="Recusas">O que falta ou se contradiz na configuração publicada; com alguma, o item não pode ser publicado.</param>
public sealed record ExigenciaDoCalculoNaPublicacao(bool CalculoExigido, IReadOnlyList<DomainError> Recusas);
