namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;

/// <summary>Quando a pessoa tenta guardar ou enviar o formulário, diante do prazo de envio dele e da análise do cadastro.</summary>
/// <param name="Prazo">O prazo de envio do formulário para a convocação.</param>
/// <param name="Agora">O instante da tentativa.</param>
/// <param name="Fuso">O fuso em que o prazo se escreve para a pessoa.</param>
public sealed record MomentoDoPreenchimento(JanelaDeTempo Prazo, DateTimeOffset Agora, TimeZoneInfo Fuso)
{
    /// <summary>
    /// Se o formulário não aceita novo envio agora porque alguém está com o cadastro e não o concluiu (UNI-REQ-0625). Vale só para o
    /// envio, e não para o que se guarda sem enviar.
    /// </summary>
    public bool CadastroEmAnalise { get; init; }

    public IReadOnlyList<FieldError> RecusasDoPrazo() =>
        PrazosDeEnvioDosFormularios.RecusaDoEnvio(Prazo, Agora, Fuso) is { } foraDoPrazo ? [new FieldError(null, foraDoPrazo)] : [];
}
