namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

/// <summary>
/// O que identifica o mesmo dado entre um envio e outro da inscrição, no histórico das respostas (ADR-0141). A pessoa do grupo entra
/// pelo identificador que o formulário lhe dá, que não muda de um envio para outro.
/// </summary>
/// <param name="Posicao">A posição do valor na resposta com vários valores; nula na resposta de valor único e no aceite.</param>
/// <param name="PreenchimentoDoAceite">
/// Só no aceite de termo: o mesmo termo pode ser aceito em mais de um formulário. Nulo na resposta e no endereço, que são únicos na inscrição.
/// </param>
internal sealed record ChaveDaRespostaNoHistorico(
    string? GrupoCodigo, string? MembroId, string DadoCodigo, int? Posicao, Guid? PreenchimentoDoAceite = null);
