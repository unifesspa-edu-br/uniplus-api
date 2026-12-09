namespace Unifesspa.UniPlus.Configuracao.Domain.Entities;

using System.Globalization;
using System.Text;

using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Kernel.Results;

internal static class ConferenciaDaSiglaDoCampus
{
    private const int SiglaMinLength = 1;
    private const int SiglaMaxLength = 20;

    public static void Conferir(string? sigla, List<FieldError> erros)
    {
        if (string.IsNullOrWhiteSpace(sigla))
        {
            erros.Add(new("sigla", new DomainError(CampusErrorCodes.SiglaObrigatoria, "Sigla do Campus é obrigatória.")));
            return;
        }

        string aparada = sigla.Trim();
        ConferirTamanhoEAcentuacao(aparada, erros);
        if (aparada.Any(char.IsWhiteSpace))
        {
            erros.Add(new("sigla", new DomainError(CampusErrorCodes.SiglaEspacoInternoInvalido,
                "A sigla do campus não pode conter espaços internos. Remova os espaços entre os caracteres e envie de novo.")));
        }
    }

    private static void ConferirTamanhoEAcentuacao(string sigla, List<FieldError> erros)
    {
        if (sigla.Length is < SiglaMinLength or > SiglaMaxLength)
        {
            erros.Add(new("sigla", new DomainError(CampusErrorCodes.SiglaTamanho,
                $"Sigla do Campus deve ter entre {SiglaMinLength} e {SiglaMaxLength} caracteres.")));
        }
        else if (ContemAcentuacaoGrafica(sigla))
        {
            erros.Add(new("sigla", new DomainError(CampusErrorCodes.SiglaAcentuacaoInvalida,
                "A sigla do Campus não pode conter acentuação gráfica.")));
        }
    }

    private static bool ContemAcentuacaoGrafica(string valor) =>
        valor.EnumerateRunes().Any(static caractere =>
            caractere.ToString().Normalize(NormalizationForm.FormD).EnumerateRunes()
                .Any(static parte => Rune.GetUnicodeCategory(parte) == UnicodeCategory.NonSpacingMark));
}
