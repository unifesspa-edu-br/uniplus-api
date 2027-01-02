namespace Unifesspa.UniPlus.Verificador.Autoria;

/// <summary>Por que os dados de autoria de um arquivo não puderam ser retirados. Nunca acompanha texto do arquivo.</summary>
public enum CausaDaAutoriaNaoRetirada
{
    /// <summary>O documento tem assinatura digital, que a retirada invalidaria.</summary>
    Assinado = 1,

    /// <summary>O pacote ou alguma parte dele está cifrado.</summary>
    Protegido = 2,

    /// <summary>O documento guarda outro documento, ou versões anteriores dele mesmo, com autoria própria.</summary>
    ConteudoIncorporado = 3,

    /// <summary>O documento aponta para um arquivo de outra máquina ou pasta, e o caminho costuma trazer o nome do usuário.</summary>
    VinculoComOutroArquivo = 4,

    /// <summary>O texto mostra um dado que seria retirado ou a pasta do arquivo, e a retirada mudaria o que se lê.</summary>
    CampoQueMostraAutoria = 5,

    /// <summary>O pacote ou alguma parte dele não pôde ser lido.</summary>
    EstruturaInvalida = 6,

    /// <summary>O pacote tem partes demais, expande além do limite ou traz um XML grande demais.</summary>
    LimiteExcedido = 7,

    /// <summary>O arquivo regravado ainda tem autoria, ou uma parte sem autoria mudou, faltou ou sobrou.</summary>
    ResultadoNaoConferido = 8,
}
