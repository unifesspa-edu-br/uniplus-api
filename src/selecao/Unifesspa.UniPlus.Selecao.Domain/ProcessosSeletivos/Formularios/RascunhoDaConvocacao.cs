namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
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

        return !jaEnviado && prazo.Completa && prazo.PosicaoDe(agora) == PosicaoNaJanela.Dentro;
    }
}
