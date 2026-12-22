namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.NotaDaOferta;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>Por que a edição do ENEM foi a usada na oferta.</summary>
public enum MotivoDaEscolhaDaEdicao
{
    [CodigoDeContrato("SO_UMA_EDICAO_VALIDA", "Só uma edição válida")]
    SoUmaEdicaoValida = 1,

    [CodigoDeContrato("MAIOR_NOTA", "Maior nota")]
    MaiorNota = 2,

    [CodigoDeContrato("DESEMPATE_POR_AREA", "Desempate por área")]
    DesempatePorArea = 3,

    /// <summary>As edições empataram na nota e em todas as áreas do desempate: vale a de maior ano.</summary>
    [CodigoDeContrato("EDICAO_MAIS_RECENTE", "Edição mais recente")]
    EdicaoMaisRecente = 4,
}
