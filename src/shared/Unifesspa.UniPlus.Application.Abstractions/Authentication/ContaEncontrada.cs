namespace Unifesspa.UniPlus.Application.Abstractions.Authentication;

/// <summary>A conta que o provedor de identidade confirmou para um CPF.</summary>
/// <param name="Emissor">O emissor aceito para as contas do ambiente.</param>
/// <param name="ContaId">O identificador da conta, igual ao <c>sub</c> que o Uni+ aceita.</param>
/// <param name="NomeParaExibicao">O nome com que a pessoa é mostrada a quem designa.</param>
/// <param name="Email">O e-mail da conta serve para conferir o domínio e, na portaria das bancas, é guardado cifrado para os convites; não se mostra nem se registra. Nulo quando a conta não tem.</param>
public sealed record ContaEncontrada(string Emissor, string ContaId, string NomeParaExibicao, string? Email)
{
    /// <summary>Não imprime o identificador, o nome nem o e-mail: o texto da conta pode ir parar em registro de execução.</summary>
    public override string ToString() => nameof(ContaEncontrada);
}
