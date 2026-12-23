namespace Unifesspa.UniPlus.Verificador.Assinaturas.Pdf;

/// <summary>Por que uma revisão do PDF não é aceita.</summary>
public enum RecusaDaRevisao
{
    /// <summary>A revisão está escrita de um modo que o sistema não prevê.</summary>
    FormatoNaoReconhecido = 1,

    /// <summary>A revisão muda no PDF mais do que uma assinatura precisa mudar.</summary>
    AlteracaoAlemDaAssinatura = 2,
}
