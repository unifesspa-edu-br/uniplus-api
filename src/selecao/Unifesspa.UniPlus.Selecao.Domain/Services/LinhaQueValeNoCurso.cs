namespace Unifesspa.UniPlus.Selecao.Domain.Services;

public enum DestinoDaLinhaNoCurso
{
    /// <summary>A linha decidida pela banca concorre no curso.</summary>
    Vale = 1,

    /// <summary>Há linha que concorre no curso e ainda falta a decisão da banca.</summary>
    AguardaDecisao = 2,

    /// <summary>Nenhuma linha tem avaliação no curso.</summary>
    SemLinha = 3,

    /// <summary>Todas as linhas são eliminadas no curso, mesmo que a banca já tenha decidido por uma delas.</summary>
    NenhumaConcorre = 4
}

/// <param name="NumeroDaLinha">
/// Quando nenhuma linha concorre, é só a linha de onde saem as notas e a causa registradas da eliminação: ela não concorre no curso.
/// </param>
public sealed record LinhaQueValeNoCurso(int? NumeroDaLinha, DestinoDaLinhaNoCurso Destino);
