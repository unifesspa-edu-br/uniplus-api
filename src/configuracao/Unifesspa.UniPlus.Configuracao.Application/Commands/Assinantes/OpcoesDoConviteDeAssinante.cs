namespace Unifesspa.UniPlus.Configuracao.Application.Commands.Assinantes;

using Microsoft.Extensions.Options;

/// <summary>
/// O endereço da página em que a pessoa confirma o aceite do papel de assinante. O convite acrescenta a referência no
/// fragmento do endereço, que o navegador não envia ao servidor.
/// </summary>
public sealed class OpcoesDoConviteDeAssinante
{
    public const string Secao = "Configuracao:ConviteDeAssinante";

    public string BaseUrl { get; set; } = string.Empty;
}

internal sealed class ValidadorDasOpcoesDoConviteDeAssinante : IValidateOptions<OpcoesDoConviteDeAssinante>
{
    public ValidateOptionsResult Validate(string? name, OpcoesDoConviteDeAssinante options)
    {
        ArgumentNullException.ThrowIfNull(options);
        return EnderecoValido(options.BaseUrl)
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail($"{OpcoesDoConviteDeAssinante.Secao}:BaseUrl deve ser um endereço absoluto http ou https, sem parâmetros nem fragmento.");
    }

    private static bool EnderecoValido(string? endereco) =>
        Uri.TryCreate(endereco, UriKind.Absolute, out Uri? uri)
        && uri.Scheme is "http" or "https"
        && string.IsNullOrEmpty(uri.Query)
        && string.IsNullOrEmpty(uri.Fragment);
}
