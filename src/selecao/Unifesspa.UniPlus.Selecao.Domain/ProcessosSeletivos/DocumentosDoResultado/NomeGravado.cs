namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;

/// <summary>Um dado de nome de uma inscrição, sem decifrar: o nome, o nome social ou a preferência pelo nome social.</summary>
/// <param name="Valor">
/// O valor em texto JSON, como <c>"Joao"</c>, com as aspas, ou <c>true</c>; se <paramref name="Cifrado"/>, a cifra desse texto, em Base64.
/// </param>
/// <param name="Cifrado">
/// Diz a quem lê o nome se é preciso decifrar. Fica fora do resumo do documento: um texto JSON nunca é igual a uma cifra em Base64, e passar
/// de um a outro já muda <paramref name="Valor"/>.
/// </param>
public sealed record NomeGravado(Guid InscricaoId, string DadoCodigo, string Valor, bool Cifrado)
{
    /// <summary>Só a identidade da inscrição: o valor gravado não pode sair em registro nem em mensagem.</summary>
    public override string ToString() => $"Inscrição {InscricaoId}";
}
