namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.OrdemDosCandidatos;

using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>A posição de uma pessoa na ordem da oferta.</summary>
/// <param name="Posicao">A posição, a partir de 1.</param>
/// <param name="EmpateSemCriterio">
/// O número do empate que nenhum critério do edital resolve, igual para todas as pessoas empatadas; nulo quando a posição foi
/// decidida pela nota ou por um critério. Entre pessoas do mesmo empate, a posição não é decisão.
/// </param>
/// <param name="Desempate">
/// O critério que separou a pessoa da anterior; nulo para a primeira pessoa, quando foi a nota que as separou e entre pessoas do mesmo empate
/// sem critério.
/// </param>
public sealed record PosicaoNaOrdem(int Posicao, Guid InscricaoId, int? EmpateSemCriterio, CriterioQueDesempatou? Desempate);
