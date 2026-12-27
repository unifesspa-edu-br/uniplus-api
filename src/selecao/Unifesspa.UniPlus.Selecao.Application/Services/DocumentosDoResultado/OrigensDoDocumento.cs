namespace Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;

/// <summary>Escolhe a implementação da origem de um documento do resultado.</summary>
public sealed class OrigensDoDocumento
{
    private readonly IOrigemDoDocumento _calculo;

    public OrigensDoDocumento(OrigemDoCalculoDaClassificacao calculo) => _calculo = calculo;

    internal OrigensDoDocumento(IOrigemDoDocumento calculo) => _calculo = calculo;

    internal IOrigemDoDocumento Da(OrigemDoDocumento origem) => origem switch
    {
        CalculoDeOrigem => _calculo,
        _ => throw new ArgumentOutOfRangeException(nameof(origem), origem, "Origem sem implementação."),
    };
}
