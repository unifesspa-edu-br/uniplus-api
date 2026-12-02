namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed partial class Inscricao
{
    public Result SalvarNaCorrecao(CorrecaoPendente correcao, PreenchimentoDoCandidato recebido,
        RespostasAdmitidas admitidas, PrecondicaoIfMatch precondicao)
    {
        ArgumentNullException.ThrowIfNull(correcao);
        if (ConferirNaoCancelada() is { } cancelada) return Result.Failure(cancelada);
        if (ConferirPrecondicao(precondicao) is { } recusada) return Result.Failure(recusada);
        Result resultado = correcao.Salvar(recebido, admitidas, Titular);
        if (resultado.IsFailure) return resultado;
        Revisao++;
        return Result.Success();
    }

    // A avaliação e a resposta leem Formulario; esta visão não deve ser gravada.
    public Inscricao ComACorrecao(CorrecaoPendente correcao)
    {
        ArgumentNullException.ThrowIfNull(correcao);
        return Reidratar(Id, ProcessoSeletivoId, Titular, Estado, correcao.Formulario, Revisao,
            new DatasDeGravacaoDaInscricao(CreatedAt, UpdatedAt));
    }
}
