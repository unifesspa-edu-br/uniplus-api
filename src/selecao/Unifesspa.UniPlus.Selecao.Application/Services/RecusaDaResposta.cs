namespace Unifesspa.UniPlus.Selecao.Application.Services;

using System.Globalization;

using Domain.Errors;

using Kernel.Results;

using Unifesspa.UniPlus.Regras.Formularios;

/// <summary>
/// A recusa da resposta que viola uma restrição do formulário, a mesma no rascunho e no envio: a da
/// faixa de data diz ao candidato os limites no dia do envio, em dd/mm/aaaa; a do endereço do Gmail diz o
/// que informar, sem repetir o que foi informado; as demais, que a resposta não atende a uma restrição.
/// </summary>
public static class RecusaDaResposta
{
    private const string OrientacaoDoGmail =
        "Informe um endereço do Gmail, terminado em @gmail.com. Se você não tem, crie uma conta Gmail.";

    public static FieldError De(string campo, AvaliacaoItem item, DateOnly diaDoEnvio)
    {
        ArgumentNullException.ThrowIfNull(item);
        return new(campo, Erro(item, diaDoEnvio));
    }

    /// <summary>A recusa do endereço que não é do Gmail, também de quem pede o código de confirmação para ele.</summary>
    public static DomainError EnderecoForaDoGmail() => new(InscricaoErrorCodes.EnderecoForaDoGmail, OrientacaoDoGmail);

    private static DomainError Erro(AvaliacaoItem item, DateOnly diaDoEnvio)
    {
        if (item.RestricoesVioladas.OfType<FaixaDeData>().FirstOrDefault() is { } faixa)
        {
            return new(InscricaoErrorCodes.DataForaDaFaixa, MensagemDaFaixa(faixa.Limites(diaDoEnvio)));
        }

        return item.RestricoesVioladas.OfType<EnderecoDoGmail>().Any()
            ? EnderecoForaDoGmail()
            : new(InscricaoErrorCodes.RespostaInvalida, $"A resposta de '{item.DadoCodigo}' não atende a uma restrição do formulário.");
    }

    /// <summary>A orientação pelos limites que se conhecem: a resposta só viola o limite que tem data.</summary>
    private static string MensagemDaFaixa((DateOnly? Minima, DateOnly? Maxima) limites) => limites switch
    {
        ({ } minima, { } maxima) => $"Informe uma data entre {Exibir(minima)} e {Exibir(maxima)}.",
        ({ } minima, null) => $"Informe uma data a partir de {Exibir(minima)}.",
        (null, { } maxima) => $"Informe uma data até {Exibir(maxima)}.",
        // A resposta só viola um limite que tem data; sem nenhum, a avaliação não a daria como violada.
        _ => throw new InvalidOperationException("A faixa de data foi dada como violada sem limite com data no dia do envio."),
    };

    private static string Exibir(DateOnly dia) => dia.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
}
