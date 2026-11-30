namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>
/// Se o dado é conhecido no formulário que entrega a exigência de documento: a situação da origem e do alcance das respostas
/// e, quando elas o permitem, a recusa de a fase em que ele fica conhecido ser posterior à da exigência.
/// </summary>
public sealed record ConhecimentoNaExigencia(ConhecimentoDoDadoNoPonto Situacao, DomainError? RecusaDaFase)
{
    /// <summary>Se o dado é conhecido no formulário da exigência, sem recusa pela fase em que ele fica conhecido.</summary>
    public bool Conhecido => Situacao == ConhecimentoDoDadoNoPonto.Conhecido && RecusaDaFase is null;

    /// <summary>A recusa do dado desconhecido no formulário da exigência, na ordem da origem, do alcance e da fase; nula quando ele é conhecido.</summary>
    public DomainError? Recusa => Situacao switch
    {
        ConhecimentoDoDadoNoPonto.Conhecido => RecusaDaFase,
        ConhecimentoDoDadoNoPonto.ForaDoProcesso => new(
            DocumentoExigidoErrorCodes.DadoNaoColetadoPeloProcesso, "O dado citado não é coletado nem derivado por este processo."),
        _ => new(
            DocumentoExigidoErrorCodes.DadoDeFormularioNaoAlcancado, "O dado citado não é conhecido no formulário que entrega a exigência."),
    };
}
