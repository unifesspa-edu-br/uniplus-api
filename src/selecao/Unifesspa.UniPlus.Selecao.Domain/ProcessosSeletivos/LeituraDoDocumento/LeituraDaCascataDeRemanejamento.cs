namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal static class LeituraDaCascataDeRemanejamento
{
    internal const string Caminho = "ordemDeRemanejamento";
    internal const string Lista = "ordemDeRemanejamento.ordens";

    internal static CascataLida Ler(CascataNoDocumento? cascata, CadastrosCitadosNoDocumento cadastros)
    {
        ArgumentNullException.ThrowIfNull(cadastros);
        return cascata is null ? CascataLida.Ausente : new(null, [], RecusasDasVagas.Partes(
            Caminho, 0, Caminho, [new FieldError(null, new DomainError(
                PreenchimentoDasVagasErrorCodes.OrdemDeRemanejamentoAntigaNaoAceita,
                "A ordem de remanejamento antiga não é mais aceita; declare o preenchimento das vagas."))]));
    }
}
