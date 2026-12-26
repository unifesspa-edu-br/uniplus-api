namespace Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>O que resultou de digitar o código de confirmação do endereço.</summary>
public enum SituacaoDoCodigoDigitado
{
    Nenhuma = 0,
    Confirmado = 1,
    Incorreto = 2,
    Vencido = 3,
    TentativasEsgotadas = 4,
}
