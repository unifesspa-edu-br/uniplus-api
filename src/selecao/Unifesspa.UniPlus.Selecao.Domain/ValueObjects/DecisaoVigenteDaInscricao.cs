namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Unifesspa.UniPlus.Selecao.Domain.Enums;

public sealed record DecisaoVigenteDaInscricao(Guid Id, ResultadoDaDecisaoDaHomologacao Resultado, Guid MotivoId, TextoSensivelCifrado? TextoComplementar, DateTimeOffset DecididoEm)
{
    public override string ToString() => nameof(DecisaoVigenteDaInscricao);
}
