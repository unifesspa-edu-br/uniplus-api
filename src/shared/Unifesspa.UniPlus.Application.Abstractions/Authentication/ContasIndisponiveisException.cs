namespace Unifesspa.UniPlus.Application.Abstractions.Authentication;

/// <summary>
/// A consulta de contas pelo CPF não pôde ser concluída. A mensagem é fixa e a exceção não guarda causa interna:
/// nenhuma das duas pode carregar o CPF, o endereço do provedor ou o corpo da resposta.
/// </summary>
public sealed class ContasIndisponiveisException : Exception
{
    private const string MensagemFixa = "A consulta de contas não está disponível no momento.";

    public ContasIndisponiveisException() : base(MensagemFixa)
    {
    }
}
