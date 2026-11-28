namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

/// <summary>A divulgação do resultado como o documento a traz: os campos públicos pelo código e a justificativa. A regra do nome abreviado é só de leitura.</summary>
public sealed record DivulgacaoNoDocumento(IReadOnlyList<string> CamposPublicos, string? Justificativa);

/// <summary>A taxa de inscrição como o documento a traz: se cobra, o valor e os fundamentos de isenção pelo código. O valor vai como o número foi escrito, sem converter; o que não cabe em decimal é recusado pelo domínio. Os rótulos dos fundamentos são só de leitura.</summary>
public sealed record TaxaNoDocumento(bool? Cobra, string? Valor, IReadOnlyList<string> Fundamentos);
