namespace Unifesspa.UniPlus.Selecao.Application.Services.NotasDoEnem;

using System.Globalization;

using Domain.Errors;

using Kernel.Results;

/// <summary>Identifica a parte informada para o retorno recebido.</summary>
public sealed record ParteInformadaDoRetorno(Guid EnvioId, int NumeroDaParte)
{
    public static (ParteInformadaDoRetorno? Parte, IReadOnlyList<FieldError> Recusas) Ler(string? envioId, string? numeroDaParte)
    {
        List<FieldError> recusas = [];
        if (!Guid.TryParse(envioId, out Guid envio) || envio == Guid.Empty)
        {
            recusas.Add(Recusa("envioId", "Informe um envio válido."));
        }
        if (!int.TryParse(numeroDaParte, NumberStyles.Integer, CultureInfo.InvariantCulture, out int numero) || numero < 0)
        {
            recusas.Add(Recusa("numeroDaParte", "Informe um número de parte válido."));
        }
        return (recusas.Count == 0 ? new(envio, numero) : null, recusas);
    }

    private static FieldError Recusa(string campo, string mensagem) =>
        new(campo, new DomainError(NotasDoEnemErrorCodes.ParteDoEnvioNaoInformada, mensagem));
}
