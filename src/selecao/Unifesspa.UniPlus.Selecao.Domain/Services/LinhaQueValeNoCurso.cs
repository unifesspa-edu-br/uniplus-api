namespace Unifesspa.UniPlus.Selecao.Domain.Services;

public enum DestinoDaLinhaNoCurso
{
    /// <summary>Existe linha que vale no curso: a decidida pela banca ou, quando nenhuma linha concorre, a que representa a pessoa.</summary>
    Vale = 1,

    /// <summary>Há linha que concorre no curso e ainda falta a decisão da banca.</summary>
    AguardaDecisao = 2,

    /// <summary>Nenhuma linha tem avaliação no curso.</summary>
    SemLinha = 3
}

public sealed record LinhaQueValeNoCurso(int? NumeroDaLinha, DestinoDaLinhaNoCurso Destino);
