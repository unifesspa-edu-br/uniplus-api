namespace Unifesspa.UniPlus.Verificador.Verificacao;

/// <summary>O que a conferência concluiu sobre a senha do PDF.</summary>
public enum RespostaSobreASenha
{
    /// <summary>A leitura não terminou; quem decide sobre o arquivo é o antivírus.</summary>
    NaoConcluida,

    /// <summary>O PDF abre sem senha, ou não pôde ser lido por outro motivo.</summary>
    AbreSemSenha,

    PedeSenha,
}
