namespace Unifesspa.UniPlus.Selecao.Application.Queries.CadastrosDaBanca;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;

using Wolverine.Attributes;

public static class ObterCadastroDaBancaQueryHandler
{
    [NonTransactional]
    public static async Task<Result<CadastroAbertoDto>> Handle(
        ObterCadastroDaBancaQuery query, AberturaDoCadastro abertura, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(abertura);
        return await abertura.AbrirAsync(query, cancellationToken).ConfigureAwait(false);
    }
}
