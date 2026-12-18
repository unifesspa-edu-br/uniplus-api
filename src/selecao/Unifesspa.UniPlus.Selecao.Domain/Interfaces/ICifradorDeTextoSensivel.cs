namespace Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public interface ICifradorDeTextoSensivel
{
    Task<TextoSensivelCifrado> CifrarAsync(TextoSensivel texto, CancellationToken cancellationToken);
    Task<TextoSensivel> DecifrarAsync(TextoSensivelCifrado cifrado, CancellationToken cancellationToken);
}
