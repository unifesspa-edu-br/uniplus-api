namespace Unifesspa.UniPlus.Authorization.Errors;

using Unifesspa.UniPlus.Kernel.Results;

/// <summary>Recusas compartilhadas da verificação de acesso.</summary>
public static class ErrosDoAcesso
{
    /// <summary>Código da recusa por aceite pendente.</summary>
    public const string CodigoAceiteDoTermoDeConfidencialidadePendente = "uniplus.auth.aceite_do_termo_de_confidencialidade_pendente";

    /// <summary>Recusa sem dados pessoais para o aceite pendente.</summary>
    public static DomainError AceiteDoTermoDeConfidencialidadePendente => new(
        CodigoAceiteDoTermoDeConfidencialidadePendente,
        "É necessário aceitar o Termo de Confidencialidade para realizar esta ação.");
}
