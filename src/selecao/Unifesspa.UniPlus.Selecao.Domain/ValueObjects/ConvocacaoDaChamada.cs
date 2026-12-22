namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Uma convocação da chamada, como o Ingresso a publicou.</summary>
/// <param name="Id">O identificador da convocação.</param>
/// <param name="InscricaoId">A inscrição convocada.</param>
/// <param name="Posicao">A posição na lista da modalidade; pode se repetir entre cursos.</param>
/// <param name="ModalidadeDeOrigem">O código da modalidade em que a pessoa foi convocada.</param>
public sealed record ConvocacaoDaChamada(Guid Id, Guid InscricaoId, int Posicao, string ModalidadeDeOrigem);
