namespace Unifesspa.UniPlus.Selecao.Application.Queries.CadastrosDaBanca;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;

using Wolverine.Attributes;

public static class ObterCadastroDaBancaQueryHandler
{
    [NonTransactional]
    public static async Task<Result<CadastroAbertoDto>> Handle(
        ObterCadastroDaBancaQuery query, QuemLeOsCadastros quemLe, AberturaDoCadastro abertura, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(quemLe);
        ArgumentNullException.ThrowIfNull(abertura);
        Result<LeitorDosCadastros> leitor = await quemLe.IdentificarAsync(query.AtoAutorizado, query.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);
        return leitor.IsFailure
            ? Result<CadastroAbertoDto>.Failure(leitor.Error!)
            : await abertura.AbrirAsync(query, leitor.Value!, cancellationToken).ConfigureAwait(false);
    }
}
