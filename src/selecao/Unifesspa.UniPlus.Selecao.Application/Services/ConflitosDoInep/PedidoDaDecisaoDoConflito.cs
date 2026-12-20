namespace Unifesspa.UniPlus.Selecao.Application.Services.ConflitosDoInep;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal sealed record PedidoDaDecisaoDoConflito(int NumeroDaLinha, string? Justificativa)
{
    // A justificativa é dado protegido: a impressão padrão do registro a levaria aos logs.
    public override string ToString() => nameof(PedidoDaDecisaoDoConflito);

    internal Result<TextoSensivel> ConferirJustificativa() => ConferirJustificativa(out _);

    internal Result<TextoSensivel> ConferirJustificativa(out TextoSensivel? textoParaComparacao)
    {
        textoParaComparacao = TextoSensivel.EhValido(Justificativa) ? TextoSensivel.Criar(Justificativa) : null;
        if (textoParaComparacao is null || Justificativa!.Length > TextoSensivel.TamanhoMaximoEmCaracteres)
        {
            return Result<TextoSensivel>.Failure(new DomainError(NotasDoEnemErrorCodes.JustificativaDaEscolhaInvalida,
                "A justificativa da escolha é obrigatória e deve ter no máximo 500 caracteres."));
        }
        return Result<TextoSensivel>.Success(textoParaComparacao);
    }
}
