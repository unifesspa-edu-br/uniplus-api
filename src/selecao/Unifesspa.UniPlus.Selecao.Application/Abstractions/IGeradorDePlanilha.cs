namespace Unifesspa.UniPlus.Selecao.Application.Abstractions;

/// <summary>Gera a planilha de um anexo do resultado no formato ODS.</summary>
public interface IGeradorDePlanilha
{
    /// <summary>
    /// Escreve a planilha em português do Brasil, com toda célula como texto, e devolve os bytes do arquivo. O mesmo conteúdo dá os mesmos
    /// bytes.
    /// </summary>
    byte[] Gerar(PlanilhaDoResultado planilha);
}
