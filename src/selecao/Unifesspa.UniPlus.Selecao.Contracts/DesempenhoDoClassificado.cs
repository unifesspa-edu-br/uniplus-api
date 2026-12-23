namespace Unifesspa.UniPlus.Selecao.Contracts;

/// <summary>O resultado da pessoa na classificação do curso.</summary>
/// <param name="OrdemDeClassificacao">A posição da pessoa entre todas as do curso.</param>
/// <param name="NotaFinal">A nota final publicada, já com o acréscimo, com ponto e as casas do edital.</param>
/// <param name="AcrescimoAplicado">Se a nota recebeu o acréscimo; nulo quando o processo não o oferece.</param>
public sealed record DesempenhoDoClassificado(int OrdemDeClassificacao, string NotaFinal, bool? AcrescimoAplicado)
{
    // Nota e acréscimo da pessoa não podem chegar a log pela representação em texto do registro.
    public override string ToString() => nameof(DesempenhoDoClassificado);
}
