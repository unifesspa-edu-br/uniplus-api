namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ListaDeEspera;

/// <summary>A colocação de uma pessoa na lista de espera de uma modalidade.</summary>
/// <param name="Colocacao">A partir de 1, sem falha nem repetição, inclusive entre pessoas empatadas.</param>
/// <param name="EmpateSemCriterio">
/// O número do empate nesta modalidade, a partir de 1, igual para todas as pessoas empatadas: a sequência entre elas não foi decidida por
/// critério do edital. Nulo sem empate, inclusive quando a outra pessoa tem o curso em outra opção, porque a 1ª opção vem antes da 2ª.
/// </param>
public sealed record ColocacaoNaListaDeEspera(int Colocacao, Guid InscricaoId, int? EmpateSemCriterio);
