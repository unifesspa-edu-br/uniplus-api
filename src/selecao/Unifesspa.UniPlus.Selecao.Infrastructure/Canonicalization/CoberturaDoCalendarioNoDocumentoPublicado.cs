namespace Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;

using System.Globalization;
using System.Text.Json.Nodes;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal static class CoberturaDoCalendarioNoDocumentoPublicado
{
    internal static string[] ChavesDaVersao(string versao) =>
        VersoesDoEnvelope.GuardaACoberturaDoCalendario(versao) ? ["inicioDaCobertura", "fimDaCobertura"] : [];

    internal static CoberturaDoCalendarioCongelada? Ler(LeitorEnvelope leitor, JsonObject bloco)
    {
        if (leitor.Falhou || !VersoesDoEnvelope.GuardaACoberturaDoCalendario(leitor.SchemaVersion))
        {
            return null;
        }

        DateOnly inicio = leitor.Data(bloco, "inicioDaCobertura", "calendarioDiasUteis");
        DateOnly fim = leitor.Data(bloco, "fimDaCobertura", "calendarioDiasUteis");
        if (leitor.Falhou)
        {
            return null;
        }

        Result<CoberturaDoCalendarioCongelada> cobertura = CoberturaDoCalendarioCongelada.Criar(inicio, fim);
        return cobertura.IsFailure ? leitor.Recusar<CoberturaDoCalendarioCongelada?>("'calendarioDiasUteis' tem cobertura invertida.") : cobertura.Value;
    }

    internal static void Acrescentar(JsonObject bloco, CoberturaDoCalendarioCongelada? cobertura)
    {
        if (cobertura is not null)
        {
            bloco["inicioDaCobertura"] = cobertura.Inicio.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            bloco["fimDaCobertura"] = cobertura.Fim.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }
    }
}
