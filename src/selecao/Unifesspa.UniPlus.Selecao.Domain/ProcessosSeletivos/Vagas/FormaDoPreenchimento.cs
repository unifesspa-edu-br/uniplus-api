namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;

using Unifesspa.UniPlus.Kernel.Results;

public sealed record FormaDoPreenchimento(IReadOnlyList<FieldError> Recusas, ItensAceitosDoPreenchimento Itens);
