namespace Unifesspa.UniPlus.Configuracao.Contracts;

using Unifesspa.UniPlus.Kernel.Domain.Enums;

/// <summary>Proteção de dados do tipo de documento.</summary>
/// <param name="Classificacao">Proteção que o documento exige, na escala única; a exigência a congela.</param>
/// <param name="Finalidade">Finalidade do tratamento do dado que o documento contém.</param>
/// <param name="HipoteseLegal">Hipótese legal do tratamento (token canônico UPPER_SNAKE).</param>
/// <param name="Aprovada">Se a proteção de dados aprovou a classificação, a finalidade e a hipótese legal do tipo.</param>
public sealed record ProtecaoDoTipoDeDocumentoView(ClassificacaoDeProtecao Classificacao, string Finalidade, string HipoteseLegal, bool Aprovada);
