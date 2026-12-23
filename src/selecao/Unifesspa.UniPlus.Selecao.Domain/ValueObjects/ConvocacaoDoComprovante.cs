namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// O que o comprovante do envio de um formulário de convocação registra além do que foi preenchido: a convocação, o
/// formulário, a versão do edital fixada na chamada e a modalidade em que a pessoa foi convocada. O comprovante da inscrição
/// não tem nada disso.
/// </summary>
public sealed record ConvocacaoDoComprovante(
    Guid ConvocacaoId, string FormularioCodigo, Guid VersaoConfiguracaoId, ModalidadeDoPreenchimento Modalidade);
