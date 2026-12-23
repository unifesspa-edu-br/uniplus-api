namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Quando a pessoa convocada pode guardar respostas sem enviar: dentro do prazo e antes do primeiro envio do formulário.</summary>
public static class RascunhoDaConvocacao
{
    /// <param name="prazo">O prazo de envio do formulário para a convocação (<see cref="PrazoEfetivoDaConvocacao"/>).</param>
    /// <param name="jaEnviado">Se o formulário já foi enviado em alguma convocação da inscrição.</param>
    /// <param name="agora">O instante em que se pergunta.</param>
    public static bool Aceito(JanelaDeTempo prazo, bool jaEnviado, DateTimeOffset agora)
    {
        ArgumentNullException.ThrowIfNull(prazo);

        return !jaEnviado && PrazosDeEnvioDosFormularios.Situacao(prazo, agora) == SituacaoDoPrazoDeEnvio.Aberto;
    }

    /// <summary>Por que o rascunho não é aceito: as duas causas são independentes e saem juntas. Vazio quando é aceito.</summary>
    /// <param name="prazo">O prazo de envio do formulário para a convocação.</param>
    /// <param name="jaEnviado">Se o formulário já foi enviado em alguma convocação da inscrição.</param>
    /// <param name="agora">O instante em que se pergunta.</param>
    /// <param name="fuso">O fuso em que o prazo se escreve para a pessoa.</param>
    public static IReadOnlyList<FieldError> Recusas(JanelaDeTempo prazo, bool jaEnviado, DateTimeOffset agora, TimeZoneInfo fuso)
    {
        List<FieldError> recusas = [];
        if (PrazosDeEnvioDosFormularios.RecusaDoEnvio(prazo, agora, fuso) is { } foraDoPrazo)
        {
            recusas.Add(new FieldError(null, foraDoPrazo));
        }

        if (jaEnviado)
        {
            recusas.Add(new FieldError(null, new DomainError(
                PreenchimentoDaConvocacaoErrorCodes.RascunhoSoAntesDoEnvio,
                "Para alterar as respostas, envie o formulário de novo dentro do prazo.")));
        }

        return recusas;
    }
}
