namespace Unifesspa.UniPlus.Verificador.Assinaturas;

/// <summary>Por que o certificado de quem assinou não é aceito.</summary>
public enum RecusaDoCertificado
{
    /// <summary>O caminho do certificado não chega a uma das raízes aceitas.</summary>
    ForaDasCadeiasAceitas = 1,

    /// <summary>O certificado, ou outro do caminho até a raiz, não está na validade no instante da conferência.</summary>
    ForaDaValidade = 2,

    /// <summary>É certificado de autoridade certificadora, ou a chave dele não serve para assinar documento.</summary>
    UsoIncompativelComAssinatura = 3,
}
