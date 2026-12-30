namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AgendaDasBancas;

using System.Globalization;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

public sealed class RedacaoDoAvisoDaSessaoTests
{
    private const string Endereco = "https://uniplus.test/portal/meus-agendamentos";
    private const string Processo = "Processo Seletivo Regular 2027";

    private const string AberturaDaAgendada = "Olá! Sua entrevista da habilitação foi agendada.";

    private const string AberturaDaAlterada =
        "Olá! As informações de uma entrevista sua da habilitação mudaram. Confira os dados atuais abaixo. Todas as suas entrevistas estão na página «Meus agendamentos».";

    private const string AcessoDaVideoconferencia =
        "Para entrar na sala, abra a página «Meus agendamentos» e entre com a mesma conta que você usou na inscrição:\n"
        + Endereco + "\n"
        + "O link da sala aparece nessa página; ele não é enviado nesta mensagem.";

    private const string AcessoDaPresencial =
        "O local está na página «Meus agendamentos». Abra a página e entre com a mesma conta que você usou na inscrição:\n"
        + Endereco;

    private const string OrientacoesDaVideoconferencia =
        "Orientações:\n"
        + "- Tire o documento de identidade do plástico.\n"
        + "- Use a câmera traseira do celular.\n"
        + "- Tenha o documento em mãos.\n"
        + "- Para entrar na sala, use a conta do Gmail que você informou para a entrevista.\n"
        + "- Entre no horário marcado e permaneça na sala aguardando a banca.";

    private const string OrientacoesDaPresencial =
        "Orientações:\n"
        + "- Tire o documento de identidade do plástico.\n"
        + "- Tenha o documento em mãos.\n"
        + "- Chegue no horário marcado e aguarde a banca no local.";

    private const string Encerramento = "Esta é uma mensagem automática. Não é preciso responder.";

    // 9h no horário de Brasília.
    private static readonly DateTimeOffset Inicio = new(2027, 2, 3, 12, 0, 0, TimeSpan.Zero);

    private static DadosDoAvisoDaSessao Dados(MotivoDoAvisoDaSessao motivo, FormaDaSessao forma, int? tolerancia = 10) =>
        new(motivo, forma, Inicio, Inicio.AddMinutes(30), tolerancia, Processo, Endereco);

    private static string Texto(MotivoDoAvisoDaSessao motivo, FormaDaSessao forma, int? tolerancia) =>
        RedacaoDoAvisoDaSessao.CorpoEmTexto(Dados(motivo, forma, tolerancia));

    private static string Esperado(string abertura, string forma, string linhaDaTolerancia, string acesso, string orientacoes) =>
        $"{abertura}\n\n"
        + $"Processo seletivo: {Processo}\n"
        + "Data: quarta-feira, 3 de fevereiro de 2027\n"
        + "Horário: das 9h às 9h30 (horário de Brasília)\n"
        + $"Forma: {forma}{linhaDaTolerancia}\n\n"
        + $"{acesso}\n\n{orientacoes}\n\n{Encerramento}";

    [Theory(DisplayName = "As quatro mensagens têm o texto aprovado com cada valor de tolerância")]
    [InlineData(null, "")]
    [InlineData(0, "\nTolerância de atraso: não há.")]
    [InlineData(1, "\nTolerância de atraso: até 1 minuto depois do horário de início.")]
    [InlineData(10, "\nTolerância de atraso: até 10 minutos depois do horário de início.")]
    public void CorpoEmTexto_CadaMotivoFormaETolerancia_TemOTextoAprovado(int? minutos, string linha)
    {
        Texto(TextosDoAvisoDaSessao.Agendada, FormaDaSessao.Videoconferencia, minutos).Should().Be(
            Esperado(AberturaDaAgendada, "por videoconferência", linha, AcessoDaVideoconferencia, OrientacoesDaVideoconferencia));
        Texto(TextosDoAvisoDaSessao.Alterada, FormaDaSessao.Videoconferencia, minutos).Should().Be(
            Esperado(AberturaDaAlterada, "por videoconferência", linha, AcessoDaVideoconferencia, OrientacoesDaVideoconferencia));
        Texto(TextosDoAvisoDaSessao.Agendada, FormaDaSessao.Presencial, minutos).Should().Be(
            Esperado(AberturaDaAgendada, "presencial", linha, AcessoDaPresencial, OrientacoesDaPresencial));
        Texto(TextosDoAvisoDaSessao.Alterada, FormaDaSessao.Presencial, minutos).Should().Be(
            Esperado(AberturaDaAlterada, "presencial", linha, AcessoDaPresencial, OrientacoesDaPresencial));
    }

    [Fact(DisplayName = "Cada motivo do aviso tem assunto e finalidade próprios")]
    public void Motivo_CadaUm_TemAssuntoEFinalidadeProprios()
    {
        TextosDoAvisoDaSessao.Agendada.Assunto.Should().Be("Uni+: sua entrevista foi agendada");
        TextosDoAvisoDaSessao.Agendada.Finalidade.Should().Be("selecao.sessao-agendada");
        TextosDoAvisoDaSessao.Alterada.Assunto.Should().Be("Uni+: sua entrevista foi alterada");
        TextosDoAvisoDaSessao.Alterada.Finalidade.Should().Be("selecao.sessao-alterada");
    }

    [Theory(DisplayName = "Sem o nome divulgado do processo, a linha do processo não aparece")]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void CorpoEmTextoEHtml_SemNomeDoProcesso_OmiteALinha(string? nome)
    {
        DadosDoAvisoDaSessao dados = Dados(TextosDoAvisoDaSessao.Agendada, FormaDaSessao.Presencial) with { NomeDoProcesso = nome };

        RedacaoDoAvisoDaSessao.CorpoEmTexto(dados).Should().StartWith($"{AberturaDaAgendada}\n\nData: ");
        RedacaoDoAvisoDaSessao.CorpoEmHtml(dados).Should().StartWith($"<p>{AberturaDaAgendada}</p><p>Data: ");
    }

    [Theory(DisplayName = "Data e hora saem no horário de Brasília, com os minutos quando houver")]
    [InlineData("2027-02-03T17:05:00Z", 55, "Data: quarta-feira, 3 de fevereiro de 2027\nHorário: das 14h05 às 15h (horário de Brasília)")]
    [InlineData("2027-02-04T01:30:00Z", 20, "Data: quarta-feira, 3 de fevereiro de 2027\nHorário: das 22h30 às 22h50 (horário de Brasília)")]
    public void CorpoEmTexto_InstanteEmUtc_SaiNoHorarioDeBrasilia(string inicio, int duracao, string linhas)
    {
        DateTimeOffset instante = DateTimeOffset.Parse(inicio, CultureInfo.InvariantCulture);
        DadosDoAvisoDaSessao dados = Dados(TextosDoAvisoDaSessao.Agendada, FormaDaSessao.Presencial) with
        {
            IniciaEm = instante,
            TerminaEm = instante.AddMinutes(duracao),
        };

        RedacaoDoAvisoDaSessao.CorpoEmTexto(dados).Should().Contain(linhas);
    }

    [Fact(DisplayName = "O HTML da videoconferência tem o mesmo conteúdo do texto e escapa o nome do processo")]
    public void CorpoEmHtml_Videoconferencia_TemOMesmoConteudoComOsValoresEscapados()
    {
        DadosDoAvisoDaSessao dados = Dados(TextosDoAvisoDaSessao.Agendada, FormaDaSessao.Videoconferencia);

        RedacaoDoAvisoDaSessao.CorpoEmHtml(dados with { NomeDoProcesso = "Processo <A> & \"B\"" }).Should().Be(
            $"<p>{AberturaDaAgendada}</p>"
            + "<p>Processo seletivo: Processo &lt;A&gt; &amp; &quot;B&quot;<br>Data: quarta-feira, 3 de fevereiro de 2027<br>"
            + "Horário: das 9h às 9h30 (horário de Brasília)<br>Forma: por videoconferência<br>"
            + "Tolerância de atraso: até 10 minutos depois do horário de início.</p>"
            + "<p>Para entrar na sala, abra a página «Meus agendamentos» e entre com a mesma conta que você usou na inscrição:<br>"
            + $"<a href=\"{Endereco}\">{Endereco}</a><br>O link da sala aparece nessa página; ele não é enviado nesta mensagem.</p>"
            + "<p>Orientações:</p><ul><li>Tire o documento de identidade do plástico.</li><li>Use a câmera traseira do celular.</li>"
            + "<li>Tenha o documento em mãos.</li><li>Para entrar na sala, use a conta do Gmail que você informou para a entrevista.</li>"
            + "<li>Entre no horário marcado e permaneça na sala aguardando a banca.</li></ul>"
            + $"<p>{Encerramento}</p>");
    }

    [Fact(DisplayName = "O HTML da sessão presencial não fala de sala nem de câmera")]
    public void CorpoEmHtml_Presencial_TemOMesmoConteudoDoTexto() =>
        RedacaoDoAvisoDaSessao.CorpoEmHtml(Dados(TextosDoAvisoDaSessao.Alterada, FormaDaSessao.Presencial, null)).Should().Be(
            $"<p>{AberturaDaAlterada}</p>"
            + $"<p>Processo seletivo: {Processo}<br>Data: quarta-feira, 3 de fevereiro de 2027<br>"
            + "Horário: das 9h às 9h30 (horário de Brasília)<br>Forma: presencial</p>"
            + "<p>O local está na página «Meus agendamentos». Abra a página e entre com a mesma conta que você usou na inscrição:<br>"
            + $"<a href=\"{Endereco}\">{Endereco}</a></p>"
            + "<p>Orientações:</p><ul><li>Tire o documento de identidade do plástico.</li><li>Tenha o documento em mãos.</li>"
            + "<li>Chegue no horário marcado e aguarde a banca no local.</li></ul>"
            + $"<p>{Encerramento}</p>");
}
