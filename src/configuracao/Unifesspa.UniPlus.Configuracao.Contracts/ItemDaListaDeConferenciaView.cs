namespace Unifesspa.UniPlus.Configuracao.Contracts;

/// <summary>Um item da lista de conferência.</summary>
/// <param name="Chave">Identifica o item dentro da lista.</param>
/// <param name="Texto">O que a pessoa confere.</param>
/// <param name="TemCondicao">Se o item declara condição e, por isso, só vale para parte das pessoas.</param>
public sealed record ItemDaListaDeConferenciaView(string Chave, string Texto, bool TemCondicao);
