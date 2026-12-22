namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ListaDeEspera;

/// <summary>A colocação de uma pessoa na lista de espera de uma modalidade.</summary>
/// <param name="Colocacao">A partir de 1, sem falha nem repetição, inclusive entre pessoas empatadas.</param>
/// <param name="EmpateSemCriterio">
/// O número do empate que a pessoa tem na ordem do curso. Quando ele se repete na mesma modalidade, a sequência entre essas pessoas não
/// foi decidida por critério do edital.
/// </param>
public sealed record ColocacaoNaListaDeEspera(int Colocacao, Guid InscricaoId, int? EmpateSemCriterio);
