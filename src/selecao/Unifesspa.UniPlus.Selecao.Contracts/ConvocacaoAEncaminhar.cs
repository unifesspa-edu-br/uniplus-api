namespace Unifesspa.UniPlus.Selecao.Contracts;

/// <summary>Um item da lista de uma chamada, com o que decide as bancas dele.</summary>
/// <param name="InscricaoId">A inscrição convocada.</param>
/// <param name="Posicao">A posição na lista da modalidade; pode se repetir entre cursos.</param>
/// <param name="ModalidadeDeOrigem">O código da modalidade em que a pessoa foi convocada.</param>
public sealed record ConvocacaoAEncaminhar(Guid InscricaoId, int Posicao, string ModalidadeDeOrigem);
