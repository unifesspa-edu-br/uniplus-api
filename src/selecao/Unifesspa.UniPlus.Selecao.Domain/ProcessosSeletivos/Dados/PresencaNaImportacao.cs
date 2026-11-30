namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;

/// <summary>
/// O dado derivado "veio na importação" de um dado básico (UNI-REQ-0151) e os dados que formam o dado, na
/// granularidade em que ele vale: o RG vale com número, órgão, UF e data. O dado de presença não depende de
/// outro dado, e é por isso que o campo que complementa o dado pode citá-lo sem formar ciclo com ele.
/// </summary>
public sealed record PresencaNaImportacao(string Dado, IReadOnlySet<string> DadosDoDadoBasico);
