namespace Unifesspa.UniPlus.Selecao.Application.Services.DecisaoDaHomologacao;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal sealed class ComparacaoDoParecer(ICifradorDeTextoSensivel cifrador)
{
    internal async Task<bool> EhRepeticaoAsync(ResultadoDaDecisaoDaHomologacao resultado, Guid motivoId,
        TextoSensivel? texto, DecisaoVigenteDaInscricao? vigente, CancellationToken ct)
    {
        if (vigente is null || resultado != vigente.Resultado || motivoId != vigente.MotivoId)
            return false;
        if (resultado == ResultadoDaDecisaoDaHomologacao.Deferida)
            return texto is null && vigente.TextoComplementar is null;
        if (texto is null || vigente.TextoComplementar is null)
            return texto is null && vigente.TextoComplementar is null;
        TextoSensivel anterior = await cifrador.DecifrarAsync(vigente.TextoComplementar, ct).ConfigureAwait(false);
        return texto.MesmoTexto(anterior);
    }
}
