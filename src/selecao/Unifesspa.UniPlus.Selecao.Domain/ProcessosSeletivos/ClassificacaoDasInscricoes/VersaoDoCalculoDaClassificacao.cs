namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;

/// <summary>
/// A versão da forma de calcular a classificação. A partir do primeiro cálculo gravado, sobe em 1 a cada mudança que possa dar outro
/// resultado às mesmas entradas: sem isso, um cálculo feito com a fórmula antiga pareceria atual.
/// </summary>
public static class VersaoDoCalculoDaClassificacao
{
    public const int Atual = 1;
}
