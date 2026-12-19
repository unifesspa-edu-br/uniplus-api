namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;

using Unifesspa.UniPlus.Selecao.Domain.Entities;

public sealed record PreenchimentoDeclarado(RegraCitada? Ocupacao, RegraCitada? Quadro, RegraCitada? Momento, IReadOnlyList<string?>? Ordem, IReadOnlyList<LinhaDeclarada?>? Linhas);
