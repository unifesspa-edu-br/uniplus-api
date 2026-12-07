namespace Unifesspa.UniPlus.ArquivosEnviados;

/// <summary>
/// O arquivo enviado ao armazenamento por URL pré-assinada, com os dados necessários à sua verificação.
/// </summary>
public interface IArquivoEnviado
{
    Guid Id { get; }

    /// <summary>A chave do envio, alvo da URL pré-assinada de PUT.</summary>
    string ObjectKey { get; }

    /// <summary>A chave da cópia selada, definida na confirmação.</summary>
    string? ObjectKeyConfirmado { get; }

    /// <summary>O tipo de mídia que o arquivo declara e que a cópia selada leva.</summary>
    string TipoDeMidia { get; }

    string? ETag { get; }

    string ChaveDefinitivaPrevista { get; }

    FormatoDeArquivo FormatoDoConteudo { get; }

    long TamanhoMaximoBytes { get; }

}
