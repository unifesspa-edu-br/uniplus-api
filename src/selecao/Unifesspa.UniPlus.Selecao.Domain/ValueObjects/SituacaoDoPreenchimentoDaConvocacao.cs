namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>Em que ponto está o que a pessoa preencheu de um formulário para uma convocação.</summary>
/// <param name="ConvocacaoId">A convocação.</param>
/// <param name="FormularioCodigo">O formulário.</param>
/// <param name="Situacao">Rascunho ou enviado.</param>
/// <param name="EnviadoEm">O instante do envio; nulo no rascunho.</param>
public sealed record SituacaoDoPreenchimentoDaConvocacao(
    Guid ConvocacaoId, string FormularioCodigo, SituacaoDoPreenchimento Situacao, DateTimeOffset? EnviadoEm)
{
    /// <summary>Se é o envio do formulário dado, por qualquer convocação.</summary>
    public bool EnvioDe(string formularioCodigo) => FormularioCodigo == formularioCodigo && Situacao == SituacaoDoPreenchimento.Enviado;
}
