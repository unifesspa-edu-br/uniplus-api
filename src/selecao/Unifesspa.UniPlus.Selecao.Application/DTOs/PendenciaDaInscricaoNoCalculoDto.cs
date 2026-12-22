namespace Unifesspa.UniPlus.Selecao.Application.DTOs;

/// <summary>Uma inscrição que impede o cálculo da classificação pela causa consultada. Não traz nome, CPF nem modalidade.</summary>
/// <param name="InscricaoId">O identificador da inscrição.</param>
/// <param name="NumeroInscricao">O número da inscrição.</param>
/// <param name="Cursos">Os cursos escolhidos em que a pendência existe: a 1ª opção da pessoa e depois a 2ª.</param>
/// <param name="Edicoes">As edições do ENEM da pendência; vazia nas causas que não dependem de uma edição.</param>
public sealed record PendenciaDaInscricaoNoCalculoDto(
    Guid InscricaoId, string NumeroInscricao, IReadOnlyList<CursoDaPendenciaDto> Cursos, IReadOnlyList<string> Edicoes);

/// <summary>O curso da pendência.</summary>
/// <param name="OfertaCursoOrigemId">O identificador da oferta de curso.</param>
/// <param name="Nome">O nome do curso; quando dois cursos do processo têm o mesmo, vem com unidade, cidade e turno.</param>
public sealed record CursoDaPendenciaDto(Guid OfertaCursoOrigemId, string Nome);
