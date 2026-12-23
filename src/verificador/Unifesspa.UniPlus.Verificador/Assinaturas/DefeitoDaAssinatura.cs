namespace Unifesspa.UniPlus.Verificador.Assinaturas;

/// <summary>Por que uma assinatura digital não é íntegra, na ordem em que as conferências a examinam.</summary>
public enum DefeitoDaAssinatura
{
    /// <summary>O bloco não é uma assinatura CMS que se consiga ler. Dispensa todas as demais conferências.</summary>
    BlocoIlegivel = 1,

    /// <summary>O bloco traz certificados além do limite. Dispensa todas as demais conferências.</summary>
    CertificadosDemais = 2,

    /// <summary>Depois do bloco há algo diferente de zeros.</summary>
    SobraDiferenteDeZeros = 3,

    /// <summary>O bloco traz um conteúdo próprio, no lugar de assinar só o conteúdo coberto no PDF.</summary>
    ConteudoEmbutido = 4,

    /// <summary>Não há exatamente um assinante. Dispensa as conferências que dependem de quem assinou.</summary>
    QuantidadeDeAssinantesDiferenteDeUm = 5,

    /// <summary>Alguém assinou a assinatura de outra pessoa.</summary>
    ContraAssinaturaPresente = 6,

    /// <summary>A assinatura não traz atributos assinados. Dispensa a conferência do tipo do conteúdo.</summary>
    AtributosAssinadosAusentes = 7,

    /// <summary>O tipo do conteúdo falta, se repete, ou não é o de dados comuns no bloco e no atributo assinado.</summary>
    TipoDoConteudoInvalido = 8,

    /// <summary>O resumo do conteúdo é mais fraco que o SHA-256, ou desconhecido.</summary>
    ResumoNaoAceito = 9,

    /// <summary>O bloco não traz o certificado de quem assinou. Dispensa as conferências que dependem dele.</summary>
    CertificadoDeQuemAssinouAusente = 10,

    /// <summary>
    /// A chave é menor que RSA de 2048 bits ou curva elíptica de 256 bits, de outro tipo, ou ilegível. Dispensa a
    /// conferência da correspondência, que depende dela.
    /// </summary>
    ChaveNaoAceita = 11,

    /// <summary>O atributo assinado que identifica o certificado aponta para outro.</summary>
    AtributoIdentificaOutroCertificado = 12,

    /// <summary>A assinatura não corresponde ao conteúdo coberto e ao certificado.</summary>
    AssinaturaNaoCorresponde = 13,
}
