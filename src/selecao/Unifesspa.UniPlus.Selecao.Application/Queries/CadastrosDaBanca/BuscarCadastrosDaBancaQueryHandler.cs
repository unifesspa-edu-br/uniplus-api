namespace Unifesspa.UniPlus.Selecao.Application.Queries.CadastrosDaBanca;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;

using Wolverine.Attributes;

public static class BuscarCadastrosDaBancaQueryHandler
{
    [NonTransactional]
    public static async Task<Result<ResultadoDaBuscaNosCadastrosDto>> Handle(
        BuscarCadastrosDaBancaQuery query, AcessoAoCadastro acesso, BuscaNosCadastros busca, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(acesso);
        ArgumentNullException.ThrowIfNull(busca);
        Result<LeitorDosCadastros> leitor = await acesso.IdentificarLeitorAsync(query.AtoAutorizado, query.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);
        return leitor.IsFailure
            ? Result<ResultadoDaBuscaNosCadastrosDto>.Failure(leitor.Error!)
            : await busca.BuscarAsync(query, leitor.Value!, cancellationToken).ConfigureAwait(false);
    }
}
