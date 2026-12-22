namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.NotaDaOferta;

/// <summary>O que a escolha apurou numa oferta de curso.</summary>
/// <param name="Comparadas">Todas as edições indicadas, em ordem de ano, inclusive as que não concorrem.</param>
/// <param name="Usada">
/// Nula quando nenhuma edição é válida. A edição sem resultado e sem eliminação é nota ausente: por si só, não elimina a pessoa.
/// </param>
public sealed record ResultadoDaEscolhaDaEdicao(IReadOnlyList<EdicaoDoEnemComparada> Comparadas, EdicaoDoEnemUsada? Usada)
{
    /// <summary>Se nenhuma das edições indicadas tem resultado no INEP: é a causa da eliminação da pessoa que se informa neste caso.</summary>
    public bool NenhumaEdicaoComResultado => Comparadas.All(static comparada => comparada.SemResultadoNoInep);
}
