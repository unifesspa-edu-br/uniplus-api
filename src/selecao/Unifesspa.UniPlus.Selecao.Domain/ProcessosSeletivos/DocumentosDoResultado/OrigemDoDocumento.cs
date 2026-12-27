namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;

using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>De onde saem os dados de um documento do resultado. A origem decide os anexos que o documento tem.</summary>
public abstract record OrigemDoDocumento
{
    private protected OrigemDoDocumento()
    {
    }

    public abstract IReadOnlyList<AnexoDoResultado> Anexos { get; }

    /// <summary>A versão atual do que o documento desta origem mostra.</summary>
    public abstract int VersaoAtualDoModelo { get; }
}

/// <summary>A classificação e a lista de espera saem de um cálculo da classificação.</summary>
public sealed record CalculoDeOrigem(Guid CalculoId) : OrigemDoDocumento
{
    // Lista única para todas as instâncias: a igualdade de duas origens depende só do identificador.
    private static readonly AnexoDoResultado[] AnexosDoCalculo = [AnexoDoResultado.Classificacao, AnexoDoResultado.ListaDeEspera];

    public override IReadOnlyList<AnexoDoResultado> Anexos => AnexosDoCalculo;

    public override int VersaoAtualDoModelo => VersaoDoModeloDoDocumento.DaClassificacao;
}

/// <summary>O resultado da habilitação sai de uma chamada.</summary>
public sealed record ChamadaDeOrigem(Guid ChamadaId) : OrigemDoDocumento
{
    private static readonly AnexoDoResultado[] AnexosDaChamada = [AnexoDoResultado.ResultadoDaHabilitacao];

    public override IReadOnlyList<AnexoDoResultado> Anexos => AnexosDaChamada;

    public override int VersaoAtualDoModelo => VersaoDoModeloDoDocumento.DaHabilitacao;
}
