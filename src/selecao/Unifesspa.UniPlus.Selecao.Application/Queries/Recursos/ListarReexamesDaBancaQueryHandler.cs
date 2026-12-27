namespace Unifesspa.UniPlus.Selecao.Application.Queries.Recursos;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos.Reexame;

using Wolverine.Attributes;

public static class ListarReexamesDaBancaQueryHandler
{
    /// <summary>
    /// <c>[NonTransactional]</c>: a consulta não grava no banco, e a transação seguraria a conexão até o registro do acesso ser confirmado.
    /// </summary>
    [NonTransactional]
    public static async Task<Result<ListaDeReexamesDaBanca>> Handle(ListarReexamesDaBancaQuery query, QuemLeOsCadastros quemLe,
        ListagemDosReexames listagem, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(quemLe);
        ArgumentNullException.ThrowIfNull(listagem);
        Result<LeitorDosCadastros> leitor = await quemLe
            .IdentificarAsync(query.AtoAutorizado, query.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);

        return leitor.IsSuccess
            ? Result<ListaDeReexamesDaBanca>.Success(
                await listagem.ListarAsync(query, leitor.Value!, cancellationToken).ConfigureAwait(false))
            : Result<ListaDeReexamesDaBanca>.Failure(leitor.Error!);
    }
}
