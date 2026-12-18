namespace Unifesspa.UniPlus.Infrastructure.Core.Authentication;

/// <summary>
/// O servidor de identidade não respondeu e o emissor das contas não pôde ser obtido. A falha é temporária. A mensagem é
/// fixa e a exceção não guarda causa interna: nenhuma das duas pode carregar o endereço do servidor.
/// </summary>
public sealed class EmissorDasContasIndisponivelException : Exception
{
    private const string MensagemFixa = "O emissor das contas não está disponível no momento.";

    public EmissorDasContasIndisponivelException() : base(MensagemFixa)
    {
    }
}
