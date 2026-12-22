namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Eliminacao;

/// <summary>Uma regra do edital que elimina uma edição do ENEM comparada, num cálculo registrado. O texto da regra é o da versão publicada.</summary>
public sealed class EliminacaoNaEdicaoComparada
{
    public Guid CalculoId { get; private init; }
    public Guid InscricaoId { get; private init; }
    public Guid OfertaCursoOrigemId { get; private init; }
    public Guid EtapaId { get; private init; }
    public string EdicaoCodigo { get; private init; } = null!;

    /// <summary>O índice da regra na lista do processo, a partir de zero.</summary>
    public int PosicaoDaRegra { get; private init; }

    public string RegraCodigo { get; private init; } = null!;
    public string RegraVersao { get; private init; } = null!;

    private EliminacaoNaEdicaoComparada()
    {
    }

    internal static EliminacaoNaEdicaoComparada Registrar(EdicaoComparadaNaNota edicao, EliminacaoAtingida eliminacao)
    {
        ArgumentNullException.ThrowIfNull(edicao);
        ArgumentNullException.ThrowIfNull(eliminacao);
        return new()
        {
            CalculoId = edicao.CalculoId,
            InscricaoId = edicao.InscricaoId,
            OfertaCursoOrigemId = edicao.OfertaCursoOrigemId,
            EtapaId = edicao.EtapaId,
            EdicaoCodigo = edicao.EdicaoCodigo,
            PosicaoDaRegra = eliminacao.Posicao,
            RegraCodigo = eliminacao.Regra.Codigo,
            RegraVersao = eliminacao.Regra.Versao,
        };
    }
}
