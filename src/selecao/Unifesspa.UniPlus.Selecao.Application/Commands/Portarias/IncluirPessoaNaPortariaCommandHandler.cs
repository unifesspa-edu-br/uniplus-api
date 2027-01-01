namespace Unifesspa.UniPlus.Selecao.Application.Commands.Portarias;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services.Portarias;

/// <summary>
/// Inclui a pessoa na portaria, na ordem em que cada passo depende do anterior: permissão, conferência do pedido e busca da
/// conta, trava da portaria, conferência do que está gravado e gravação.
/// </summary>
public sealed class IncluirPessoaNaPortariaCommandHandler(
    AcessoDaConsultaPorPortaria acesso,
    BuscaDaPessoaAIncluir busca,
    ConferenciaDaInclusao conferencia,
    GravacaoDaInclusao gravacao)
{
    public async Task<(Result<PessoaIncluidaDto> Resposta, IEnumerable<object> Mensagens)> Handle(
        IncluirPessoaNaPortariaCommand comando, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(comando);
        Result<PortariaConsultada> portaria = await acesso.DecidirAsync(comando.ProcessoId, comando.PortariaId, cancellationToken)
            .ConfigureAwait(false);

        return portaria.IsFailure
            ? (Result<PessoaIncluidaDto>.Failure(portaria.Error!), [])
            : await IncluirAsync(comando, portaria.Value!, cancellationToken).ConfigureAwait(false);
    }

    private async Task<(Result<PessoaIncluidaDto>, IEnumerable<object>)> IncluirAsync(
        IncluirPessoaNaPortariaCommand comando, PortariaConsultada portaria, CancellationToken cancellationToken)
    {
        Result<PessoaProcurada> procurada = await busca.ProcurarAsync(portaria.Decisao, comando.Pedido, cancellationToken)
            .ConfigureAwait(false);
        if (procurada.IsFailure) return (Result<PessoaIncluidaDto>.ValidationFailure(procurada.Errors), []);

        Result<InclusaoConferida> conferida = await conferencia
            .ConferirAsync(portaria, comando.Pedido, procurada.Value!, cancellationToken)
            .ConfigureAwait(false);

        return conferida.IsFailure
            ? (Result<PessoaIncluidaDto>.ValidationFailure(conferida.Errors), [])
            : await gravacao.GravarAsync(conferida.Value!, conferida.Value!.AnaliseId, comando.Pedido.Termo, cancellationToken)
                .ConfigureAwait(false);
    }
}
