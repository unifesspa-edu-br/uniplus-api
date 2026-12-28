namespace Unifesspa.UniPlus.Selecao.Application.Commands.Portarias;

/// <summary>Os arquivos de termos que deixaram de existir, a apagar depois de o verificador não poder mais gravá-los.</summary>
public sealed record RemoverArquivosDosTermosDaBanca(IReadOnlyList<string> Chaves)
{
    public static TimeSpan Atraso { get; } = TimeSpan.FromDays(3);
}
