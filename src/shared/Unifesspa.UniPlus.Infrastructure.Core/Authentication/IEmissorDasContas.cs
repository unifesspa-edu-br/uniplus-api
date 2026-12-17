namespace Unifesspa.UniPlus.Infrastructure.Core.Authentication;

/// <summary>Obtém o emissor aceito para as contas do ambiente.</summary>
public interface IEmissorDasContas
{
    /// <summary>Obtém o emissor publicado pelo provedor de identidade.</summary>
    Task<string> ObterAsync(CancellationToken cancellationToken);
}
