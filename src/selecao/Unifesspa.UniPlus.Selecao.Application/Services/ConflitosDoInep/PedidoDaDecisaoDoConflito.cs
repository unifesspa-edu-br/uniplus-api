namespace Unifesspa.UniPlus.Selecao.Application.Services.ConflitosDoInep;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal sealed record PedidoDaDecisaoDoConflito(int NumeroDaLinha, string? Justificativa)
{
    // A justificativa é dado protegido: a impressão padrão do registro a levaria aos logs.
    public override string ToString() => nameof(PedidoDaDecisaoDoConflito);

    internal Result<TextoSensivel> ConferirJustificativa()
    {
        if (Justificativa is null || Justificativa.Length > TextoSensivel.TamanhoMaximoEmCaracteres || !TextoSensivel.EhValido(Justificativa))
        {
            return Result<TextoSensivel>.Failure(new DomainError(NotasDoEnemErrorCodes.JustificativaDaEscolhaInvalida,
                "A justificativa da escolha é obrigatória e deve ter no máximo 500 caracteres."));
        }
        return Result<TextoSensivel>.Success(TextoSensivel.Criar(Justificativa));
    }
}
