namespace Unifesspa.UniPlus.Selecao.Application;

using Unifesspa.UniPlus.Application.Abstractions.Email;

internal sealed class FinalidadesDeEmailDaSelecao : IFinalidadesDeEmailDoModulo
{
    public const string SessaoAgendada = "selecao.sessao-agendada";
    public const string SessaoAlterada = "selecao.sessao-alterada";

    public string Modulo => ModuloEmissorDeEmailDaSelecao.Nome;

    public IReadOnlyCollection<string> Finalidades { get; } = Array.AsReadOnly<string>([SessaoAgendada, SessaoAlterada]);
}
