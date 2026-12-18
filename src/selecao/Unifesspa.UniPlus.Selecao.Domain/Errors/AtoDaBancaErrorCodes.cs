namespace Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>Códigos de erro comuns aos atos que uma banca pratica sobre a configuração publicada do processo.</summary>
public static class AtoDaBancaErrorCodes
{
    /// <summary>A configuração vigente mudou depois que o acesso ao ato foi decidido.</summary>
    public const string ConfiguracaoMudou = "AtoDaBanca.ConfiguracaoMudou";
    public const string DesignacaoMudou = "uniplus.selecao.ato_da_banca.designacao_mudou";
}
