namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.OrdemDosCandidatos;

/// <summary>A posição de uma pessoa na ordem da oferta.</summary>
/// <param name="Posicao">A posição, a partir de 1.</param>
/// <param name="EmpateSemCriterio">
/// O número do empate que nenhum critério do edital resolve, igual para todas as pessoas empatadas; nulo quando a posição foi
/// decidida pela nota ou por um critério. Entre pessoas do mesmo empate, a posição não é decisão.
/// </param>
public sealed record PosicaoNaOrdem(int Posicao, Guid InscricaoId, int? EmpateSemCriterio);
