namespace Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas;

/// <summary>O que cada instalação informa sobre o aviso por e-mail da sessão da banca.</summary>
public sealed class AvisoDaSessaoOptions
{
    public const string SectionName = "Selecao:AvisoDaSessao";

    /// <summary>O endereço da página «Meus agendamentos», que o e-mail leva.</summary>
    public string EnderecoDosAgendamentos { get; set; } = string.Empty;

    /// <summary>Sem endereço configurado o aviso fica indisponível.</summary>
    public bool Disponivel => !string.IsNullOrWhiteSpace(EnderecoDosAgendamentos);

    /// <summary>A configuração ausente é aceita; o endereço informado precisa ser válido.</summary>
    public bool ConfiguracaoValida => !Disponivel || Valido;

    /// <summary>Se o endereço pode apontar à página de agendamentos, sem credenciais, parâmetros ou fragmento.</summary>
    public bool Valido =>
        Uri.TryCreate(EnderecoDosAgendamentos, UriKind.Absolute, out Uri? endereco)
        && endereco.Scheme is "http" or "https"
        && endereco.Host.Length > 0
        && !endereco.IdnHost.TrimEnd('.').Equals("meet.google.com", StringComparison.OrdinalIgnoreCase)
        && endereco.UserInfo.Length == 0
        && endereco.Query.Length == 0
        && endereco.Fragment.Length == 0;
}
