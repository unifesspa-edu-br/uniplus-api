namespace Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas;

/// <summary>O que muda na mensagem pelo motivo do aviso: a finalidade do pedido, o assunto e a abertura.</summary>
internal sealed record MotivoDoAvisoDaSessao(string Finalidade, string Assunto, string Abertura);

/// <summary>O que muda na mensagem pela forma da sessão.</summary>
internal sealed record TextosDaFormaDaSessao(
    string Forma, string ChamadaDoAcesso, string? ObservacaoDoAcesso, IReadOnlyList<string> Orientacoes);

/// <summary>Todo o texto do aviso por e-mail da sessão da banca.</summary>
internal static class TextosDoAvisoDaSessao
{
    public const string TituloDasOrientacoes = "Orientações:";
    public const string Encerramento = "Esta é uma mensagem automática. Não é preciso responder.";

    public static MotivoDoAvisoDaSessao Agendada { get; } = new(
        FinalidadesDeEmailDaSelecao.SessaoAgendada,
        "Uni+: sua entrevista foi agendada",
        "Olá! Sua entrevista da habilitação foi agendada.");

    // A abertura não supõe que a pessoa recebeu o aviso anterior: a sessão pode mudar antes de o primeiro e-mail sair.
    public static MotivoDoAvisoDaSessao Alterada { get; } = new(
        FinalidadesDeEmailDaSelecao.SessaoAlterada,
        "Uni+: sua entrevista foi alterada",
        "Olá! As informações de uma entrevista sua da habilitação mudaram. Confira os dados atuais abaixo. "
            + "Todas as suas entrevistas estão na página «Meus agendamentos».");

    public static TextosDaFormaDaSessao Videoconferencia { get; } = new(
        "Forma: por videoconferência",
        "Para entrar na sala, abra a página «Meus agendamentos» e entre com a mesma conta que você usou na inscrição:",
        "O link da sala aparece nessa página; ele não é enviado nesta mensagem.",
        [
            "Tire o documento de identidade do plástico.",
            "Use a câmera traseira do celular.",
            "Tenha o documento em mãos.",
            "Para entrar na sala, use a conta do Gmail que você informou para a entrevista.",
            "Entre no horário marcado e permaneça na sala aguardando a banca.",
        ]);

    public static TextosDaFormaDaSessao Presencial { get; } = new(
        "Forma: presencial",
        "O local está na página «Meus agendamentos». Abra a página e entre com a mesma conta que você usou na inscrição:",
        null,
        [
            "Tire o documento de identidade do plástico.",
            "Tenha o documento em mãos.",
            "Chegue no horário marcado e aguarde a banca no local.",
        ]);

    public static string Processo(string nome) => $"Processo seletivo: {nome}";

    public static string Data(string data) => $"Data: {data}";

    public static string Horario(string inicio, string termino) => $"Horário: das {inicio} às {termino} (horário de Brasília)";

    public static string Tolerancia(int minutos) => minutos switch
    {
        0 => "Tolerância de atraso: não há.",
        1 => "Tolerância de atraso: até 1 minuto depois do horário de início.",
        _ => $"Tolerância de atraso: até {minutos} minutos depois do horário de início.",
    };
}
