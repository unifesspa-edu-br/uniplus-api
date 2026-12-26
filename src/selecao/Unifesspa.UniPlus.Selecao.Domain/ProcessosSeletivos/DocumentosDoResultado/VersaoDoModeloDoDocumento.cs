namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;

/// <summary>
/// A versão do que o documento do resultado mostra, uma por origem. Sobe em 1 a cada mudança de texto, de coluna, de ordem ou de quem
/// aparece: sem isso, um documento gerado antes pareceria atual.
/// </summary>
public static class VersaoDoModeloDoDocumento
{
    public const int DaClassificacao = 2;

    public const int DaHabilitacao = 1;
}
