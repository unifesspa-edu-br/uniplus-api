namespace Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>Códigos de erro do parecer da banca sobre os documentos de um cadastro.</summary>
public static class ParecerDaBancaErrorCodes
{
    public const string ItemDesconhecido = "ParecerDaBanca.ItemDesconhecido";
    public const string ItemRepetido = "ParecerDaBanca.ItemRepetido";
    public const string ResultadoInvalido = "ParecerDaBanca.ResultadoInvalido";

    /// <summary>O motivo não é da banca ou não tem o sentido da decisão.</summary>
    public const string MotivoInvalido = "ParecerDaBanca.MotivoInvalido";

    public const string ItemAceitoComFundamentacao = "ParecerDaBanca.ItemAceitoComFundamentacao";
    /// <summary>O documento é obrigatório e não foi apresentado: não há o que aceitar.</summary>
    public const string AceiteSemDocumento = "ParecerDaBanca.AceiteSemDocumento";

    public const string ItemDoEditalRepetido = "ParecerDaBanca.ItemDoEditalRepetido";

    /// <summary>Itens do edital descumpridos informados com resultado favorável.</summary>
    public const string ItensDoEditalNaoAdmitidos = "ParecerDaBanca.ItensDoEditalNaoAdmitidos";

    /// <summary>A data informada é de um prazo ou de uma validade que a exigência não tem.</summary>
    public const string DataNaoExigida = "ParecerDaBanca.DataNaoExigida";

    public const string ItemSemDecisao = "ParecerDaBanca.ItemSemDecisao";

    /// <summary>Quem avalia não tem permissão para abrir o documento.</summary>
    public const string ItemSemAcesso = "ParecerDaBanca.ItemSemAcesso";

    public const string AceiteComExigenciaNaoAtendida = "ParecerDaBanca.AceiteComExigenciaNaoAtendida";

    /// <summary>O parecer enviado tem o mesmo conteúdo do que vale.</summary>
    public const string Repetido = "ParecerDaBanca.Repetido";
}
