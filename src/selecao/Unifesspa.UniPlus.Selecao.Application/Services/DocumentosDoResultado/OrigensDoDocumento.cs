namespace Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;

/// <summary>Escolhe a implementação da origem de um documento do resultado.</summary>
public sealed class OrigensDoDocumento
{
    private readonly IOrigemDoDocumento _calculo;
    private readonly IOrigemDoDocumento _chamada;

    public OrigensDoDocumento(OrigemDoCalculoDaClassificacao calculo, OrigemDaListaDaChamada chamada) => (_calculo, _chamada) = (calculo, chamada);

    internal OrigensDoDocumento(IOrigemDoDocumento calculo, IOrigemDoDocumento chamada) => (_calculo, _chamada) = (calculo, chamada);

    internal IOrigemDoDocumento Da(OrigemDoDocumento origem) => origem switch
    {
        CalculoDeOrigem => _calculo,
        ChamadaDeOrigem => _chamada,
        _ => throw new ArgumentOutOfRangeException(nameof(origem), origem, "Origem sem implementação."),
    };
}
