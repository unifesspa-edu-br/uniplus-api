namespace Unifesspa.UniPlus.Application.Abstractions.Authentication;

/// <summary>A conta que o provedor de identidade confirmou para um CPF.</summary>
/// <param name="Emissor">O emissor aceito para as contas do ambiente.</param>
/// <param name="ContaId">O identificador da conta, igual ao <c>sub</c> que o Uni+ aceita.</param>
/// <param name="NomeParaExibicao">O nome com que a pessoa é mostrada a quem designa.</param>
public sealed record ContaEncontrada(string Emissor, string ContaId, string NomeParaExibicao)
{
    /// <summary>Não imprime o identificador nem o nome: o texto da conta pode ir parar em registro de execução.</summary>
    public override string ToString() => nameof(ContaEncontrada);
}
