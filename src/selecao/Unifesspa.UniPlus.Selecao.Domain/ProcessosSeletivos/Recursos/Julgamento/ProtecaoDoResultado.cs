namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;

using Unifesspa.UniPlus.Regras.Enums;

/// <summary>
/// Decide se os votos e o resultado do julgamento se gravam cifrados. Vale só ao gravar: quem lê usa a forma em que a linha
/// está, e por isso a regra pode mudar sem reescrever o que já foi gravado.
/// </summary>
internal static class ProtecaoDoResultado
{
    /// <summary>
    /// Só o resultado da classificação fica em claro. O dos outros tipos, inclusive um que venha a existir, pode revelar dado
    /// sensível da pessoa.
    /// </summary>
    internal static bool ExigeCifra(TipoMotivoDeDecisao tipo) => tipo != TipoMotivoDeDecisao.Classificacao;
}
