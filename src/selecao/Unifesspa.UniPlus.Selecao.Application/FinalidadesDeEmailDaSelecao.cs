namespace Unifesspa.UniPlus.Selecao.Application;

using Microsoft.Extensions.Options;

using Services.ConfirmacaoDoEmail;

using Unifesspa.UniPlus.Application.Abstractions.Email;

internal sealed class FinalidadesDeEmailDaSelecao(IOptions<ConfirmacaoDoEmailDaBancaOptions> confirmacaoDoEmail)
    : IFinalidadesDeEmailDoModulo
{
    public const string SessaoAgendada = "selecao.sessao-agendada";
    public const string SessaoAlterada = "selecao.sessao-alterada";
    public const string CodigoDeConfirmacaoDoEmail = "selecao.codigo-de-confirmacao-do-email";
    public const string PreAnaliseSemConclusao = "selecao.pre-analise-sem-conclusao";

    public string Modulo => ModuloEmissorDeEmailDaSelecao.Nome;

    public IReadOnlyCollection<string> Finalidades { get; } = Array.AsReadOnly<string>(
        [SessaoAgendada, SessaoAlterada, CodigoDeConfirmacaoDoEmail, PreAnaliseSemConclusao]);

    // O código vale por pouco tempo: sai pela fila própria e não é enviado depois de vencido.
    public IReadOnlyDictionary<string, TimeSpan> PrazosCurtos =>
        new Dictionary<string, TimeSpan>(StringComparer.Ordinal) { [CodigoDeConfirmacaoDoEmail] = confirmacaoDoEmail.Value.Validade };
}
