namespace Unifesspa.UniPlus.Selecao.Application.Queries.CadastrosDaBanca;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;

using Wolverine.Attributes;

public static class ListarCadastrosDaBancaQueryHandler
{
    [NonTransactional]
    public static async Task<Result<ListaDeCadastrosDaBanca>> Handle(
        ListarCadastrosDaBancaQuery query, AcessoAoCadastro acesso, ListagemDosCadastros listagem, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(acesso);
        ArgumentNullException.ThrowIfNull(listagem);
        Result<LeitorDosCadastros> leitor = await acesso.IdentificarLeitorAsync(query.AtoAutorizado, query.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);
        return leitor.IsFailure
            ? Result<ListaDeCadastrosDaBanca>.Failure(leitor.Error!)
            : Result<ListaDeCadastrosDaBanca>.Success(await listagem.ListarAsync(query, leitor.Value!, cancellationToken).ConfigureAwait(false));
    }
}
