namespace Unifesspa.UniPlus.Selecao.Application.Services;

/// <summary>Como as recusas do envio chamam o que a pessoa está enviando.</summary>
/// <param name="De">Completa «na versão fixada …».</param>
/// <param name="Deste">Completa «impede o envio …».</param>
public sealed record OQueSeEnvia(string De, string Deste)
{
    public static OQueSeEnvia Inscricao { get; } = new("da inscrição", "desta inscrição");

    public static OQueSeEnvia Formulario { get; } = new("do formulário", "deste formulário");
}
