namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>Natureza da correção conforme a criação de versão de configuração.</summary>
public enum NaturezaDaCorrecao
{
    /// <summary>A correção criou versão de configuração.</summary>
    [CodigoDeContrato("RETIFICACAO", "Retificação")]
    Retificacao = 1,

    /// <summary>A correção não criou versão de configuração.</summary>
    [CodigoDeContrato("ERRATA", "Errata")]
    Errata = 2,
}
