namespace Unifesspa.UniPlus.Selecao.Domain.Enums;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

public enum TipoDeOrigemDoLancamento
{
    [CodigoDeContrato("IMPORTACAO", "Importação")]
    Importacao = 1,

    [CodigoDeContrato("DECISAO_DE_RECURSO", "Decisão de recurso")]
    DecisaoDeRecurso = 2,
}
