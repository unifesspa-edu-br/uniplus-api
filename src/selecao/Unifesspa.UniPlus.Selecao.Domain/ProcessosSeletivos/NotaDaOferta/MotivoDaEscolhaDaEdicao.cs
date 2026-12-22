namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.NotaDaOferta;

/// <summary>Por que a edição do ENEM foi a usada na oferta.</summary>
public enum MotivoDaEscolhaDaEdicao
{
    SoUmaEdicaoValida = 1,
    MaiorNota = 2,
    DesempatePorArea = 3,

    /// <summary>As edições empataram na nota e em todas as áreas do desempate: vale a de maior ano.</summary>
    EdicaoMaisRecente = 4,
}
