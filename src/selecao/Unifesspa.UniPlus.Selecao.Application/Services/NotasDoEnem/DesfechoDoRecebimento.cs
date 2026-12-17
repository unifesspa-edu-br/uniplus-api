namespace Unifesspa.UniPlus.Selecao.Application.Services.NotasDoEnem;

using Domain.Entities;
using Domain.Enums;

public sealed record DesfechoDoRecebimento(
    LoteDeNotasDoEnem Lote, RecebimentoDeParteDoEnvio? Recebimento, EfeitoDoRecebimentoDoRetorno Efeito)
{
    public bool DoUltimoEnvio { get; init; }
}
