namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;

/// <summary>
/// Um dado de nome de uma inscrição como está gravado: o nome, o nome social ou a preferência pelo nome social. O valor gravado cifrado vem
/// cifrado, em Base64: nada é decifrado para o resumo.
/// </summary>
public sealed record NomeGravado(Guid InscricaoId, string DadoCodigo, string Valor)
{
    /// <summary>Só a identidade da inscrição: o valor gravado não pode sair em registro nem em mensagem.</summary>
    public override string ToString() => $"Inscrição {InscricaoId}";
}
