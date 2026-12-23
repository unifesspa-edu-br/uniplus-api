namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// O que o comprovante do envio de um formulário de convocação registra além do que foi preenchido: a convocação, o
/// formulário, a versão do edital fixada na chamada, a modalidade em que a pessoa foi convocada e a resposta sobre o vínculo
/// ativo que o envio usou. O comprovante da inscrição não tem nada disso.
/// </summary>
/// <param name="Vinculo">Nulo quando o envio não tinha resposta ou nenhum documento dependia dela.</param>
public sealed record ConvocacaoDoComprovante(
    Guid ConvocacaoId, string FormularioCodigo, Guid VersaoConfiguracaoId, ModalidadeDoPreenchimento Modalidade,
    VinculoVerificado? Vinculo);
