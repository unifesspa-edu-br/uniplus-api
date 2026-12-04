namespace Unifesspa.UniPlus.Selecao.Contracts;

public sealed record ProcessosQueCitamOfertaDeCurso(int Total, IReadOnlyList<string> IdentificadoresLegiveis);
