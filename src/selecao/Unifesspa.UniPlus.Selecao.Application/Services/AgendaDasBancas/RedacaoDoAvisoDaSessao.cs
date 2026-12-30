namespace Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas;

using System.Globalization;
using System.Net;

using Unifesspa.UniPlus.Kernel.Extensions;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>
/// Tudo o que o aviso informa sobre a sessão. O nome da banca, os integrantes, o local e o link da sala não são dados do
/// aviso: a pessoa os consulta, quando pode, na página de agendamentos.
/// </summary>
/// <param name="Motivo">Se a sessão foi agendada ou alterada.</param>
/// <param name="Forma">A forma da sessão.</param>
/// <param name="IniciaEm">O início da sessão.</param>
/// <param name="TerminaEm">O término da sessão.</param>
/// <param name="ToleranciaEmMinutos">A tolerância de atraso da pessoa candidata; nula quando a unidade não a informou.</param>
/// <param name="NomeDoProcesso">O nome divulgado do processo seletivo; nulo quando não há divulgação.</param>
/// <param name="EnderecoDosAgendamentos">O endereço da página «Meus agendamentos».</param>
internal sealed record DadosDoAvisoDaSessao(
    MotivoDoAvisoDaSessao Motivo,
    FormaDaSessao Forma,
    DateTimeOffset IniciaEm,
    DateTimeOffset TerminaEm,
    int? ToleranciaEmMinutos,
    string? NomeDoProcesso,
    string EnderecoDosAgendamentos);

/// <summary>Monta os corpos do aviso, em texto e em HTML, com o mesmo conteúdo. Data e hora saem no horário de Brasília.</summary>
internal static class RedacaoDoAvisoDaSessao
{
    private static readonly CultureInfo Portugues = CultureInfo.GetCultureInfo("pt-BR");

    public static string CorpoEmTexto(DadosDoAvisoDaSessao dados)
    {
        ArgumentNullException.ThrowIfNull(dados);
        TextosDaFormaDaSessao forma = DaForma(dados.Forma);
        string[] acesso = [forma.ChamadaDoAcesso, dados.EnderecoDosAgendamentos, .. Observacao(forma)];
        string[] orientacoes = [TextosDoAvisoDaSessao.TituloDasOrientacoes, .. forma.Orientacoes.Select(static o => $"- {o}")];

        return string.Join(
            "\n\n",
            dados.Motivo.Abertura,
            string.Join('\n', LinhasDosDados(dados, forma, dados.NomeDoProcesso)),
            string.Join('\n', acesso),
            string.Join('\n', orientacoes),
            TextosDoAvisoDaSessao.Encerramento);
    }

    public static string CorpoEmHtml(DadosDoAvisoDaSessao dados)
    {
        ArgumentNullException.ThrowIfNull(dados);
        TextosDaFormaDaSessao forma = DaForma(dados.Forma);
        IEnumerable<string> linhas = LinhasDosDados(dados, forma, WebUtility.HtmlEncode(dados.NomeDoProcesso));
        string[] acesso = [forma.ChamadaDoAcesso, LinkPara(dados.EnderecoDosAgendamentos), .. Observacao(forma)];
        string orientacoes = string.Concat(forma.Orientacoes.Select(static o => $"<li>{o}</li>"));

        return string.Concat(
            Paragrafo(dados.Motivo.Abertura),
            Paragrafo(string.Join("<br>", linhas)),
            Paragrafo(string.Join("<br>", acesso)),
            Paragrafo(TextosDoAvisoDaSessao.TituloDasOrientacoes),
            $"<ul>{orientacoes}</ul>",
            Paragrafo(TextosDoAvisoDaSessao.Encerramento));
    }

    private static IEnumerable<string> LinhasDosDados(DadosDoAvisoDaSessao dados, TextosDaFormaDaSessao forma, string? nomeDoProcesso)
    {
        DateTimeOffset inicio = dados.IniciaEm.ParaHorarioBrasilia();
        if (!string.IsNullOrWhiteSpace(nomeDoProcesso)) yield return TextosDoAvisoDaSessao.Processo(nomeDoProcesso);
        yield return TextosDoAvisoDaSessao.Data(inicio.ToString("dddd, d 'de' MMMM 'de' yyyy", Portugues));
        yield return TextosDoAvisoDaSessao.Horario(Hora(inicio), Hora(dados.TerminaEm.ParaHorarioBrasilia()));
        yield return forma.Forma;
        if (dados.ToleranciaEmMinutos is { } minutos) yield return TextosDoAvisoDaSessao.Tolerancia(minutos);
    }

    private static string Hora(DateTimeOffset instante) =>
        instante.ToString(instante.Minute == 0 ? "H'h'" : "H'h'mm", Portugues);

    private static TextosDaFormaDaSessao DaForma(FormaDaSessao forma) => forma switch
    {
        FormaDaSessao.Presencial => TextosDoAvisoDaSessao.Presencial,
        FormaDaSessao.Videoconferencia => TextosDoAvisoDaSessao.Videoconferencia,
        _ => throw new ArgumentOutOfRangeException(nameof(forma), forma, "Forma de sessão sem texto de aviso."),
    };

    private static string[] Observacao(TextosDaFormaDaSessao forma) =>
        forma.ObservacaoDoAcesso is { } observacao ? [observacao] : [];

    private static string LinkPara(string endereco)
    {
        string escapado = WebUtility.HtmlEncode(endereco);
        return $"<a href=\"{escapado}\">{escapado}</a>";
    }

    private static string Paragrafo(string conteudo) => $"<p>{conteudo}</p>";
}
