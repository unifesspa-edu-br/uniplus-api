namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.NotaDaOferta;

/// <summary>A edição do ENEM usada na oferta e o motivo da escolha.</summary>
/// <param name="AreaQueDecidiu">A área do desempate que decidiu a escolha; nula nos demais motivos.</param>
public sealed record EdicaoDoEnemUsada(EdicaoDoEnemComparada Comparada, MotivoDaEscolhaDaEdicao Motivo, string? AreaQueDecidiu)
{
    /// <summary>Se a edição comparada é a mesma edição do ENEM que foi usada.</summary>
    internal bool EhDe(EdicaoDoEnemComparada comparada) => Comparada.Edicao.Edicao == comparada.Edicao.Edicao;
}
