namespace Unifesspa.UniPlus.Selecao.Application.Services.PreAnalise;

using System.Globalization;
using System.Net;

using Unifesspa.UniPlus.Kernel.Extensions;

/// <summary>Tudo o que o aviso informa. Nenhum dado de pessoa candidata entra no aviso.</summary>
internal sealed record DadosDoAvisoDaPreAnalise(string CitacaoDaBanca, string NomeDoProcesso, int Quantidade, DateTimeOffset Fim);

/// <summary>Monta o assunto e os corpos do aviso. Data e hora saem no horário de Brasília.</summary>
internal static class RedacaoDoAvisoDaPreAnalise
{
    private static readonly CultureInfo Portugues = CultureInfo.GetCultureInfo("pt-BR");

    public static string Assunto(DadosDoAvisoDaPreAnalise dados) =>
        $"Pré-análise sem conclusão, prazo termina em {DataEHora(dados.Fim)}";

    public static string CorpoEmTexto(DadosDoAvisoDaPreAnalise dados) => string.Join(
        ' ',
        string.Create(Portugues, $"Há {dados.Quantidade} cadastro(s) com a pré-análise em andamento na {dados.CitacaoDaBanca},"),
        $"no processo {dados.NomeDoProcesso}.",
        "Enquanto ela não for concluída, a pessoa candidata não pode enviar de novo.",
        $"O prazo termina em {DataEHora(dados.Fim)}.",
        "Conclua a pré-análise.",
        "Se alguém não puder continuar, a presidência ou o vice da banca pode passar o cadastro a outra pessoa.");

    public static string CorpoEmHtml(DadosDoAvisoDaPreAnalise dados)
    {
        DadosDoAvisoDaPreAnalise escapados = dados with
        {
            CitacaoDaBanca = WebUtility.HtmlEncode(dados.CitacaoDaBanca),
            NomeDoProcesso = WebUtility.HtmlEncode(dados.NomeDoProcesso),
        };
        return $"<p>{CorpoEmTexto(escapados)}</p>";
    }

    private static string DataEHora(DateTimeOffset instante) =>
        instante.ParaHorarioBrasilia().ToString("dd/MM/yyyy 'às' HH:mm '(horário de Brasília)'", Portugues);
}
