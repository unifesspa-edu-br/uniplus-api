namespace Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>
/// Declara que o contrato publica o comprimento máximo do campo de texto do pedido. Só descreve o contrato: quem recusa o
/// texto longo é a regra de domínio, com a recusa de validação e o código de erro dela, e não a leitura do corpo, que
/// responderia 400.
/// </summary>
/// <remarks>
/// Num registro posicional, vale na propriedade: <c>[property: TamanhoMaximoNoContrato(500)]</c>. Não é um atributo de
/// validação do MVC.
/// </remarks>
[AttributeUsage(AttributeTargets.Property)]
public sealed class TamanhoMaximoNoContratoAttribute : Attribute
{
    public TamanhoMaximoNoContratoAttribute(int maximo)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maximo, 1);
        Maximo = maximo;
    }

    public int Maximo { get; }
}
