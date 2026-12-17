namespace Unifesspa.UniPlus.Selecao.Application.Queries.CapacidadesNaBanca;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;

using Wolverine.Attributes;

/// <summary>
/// Responde as capacidades da pessoa nas bancas do processo, sem registrar acesso. O processo que não existe é recusado como
/// em qualquer leitura; o processo sem banca elegível responde tudo falso.
/// </summary>
public static class ObterCapacidadesNaBancaQueryHandler
{
    [NonTransactional]
    public static async Task<Result<CapacidadesNaBancaDto>> Handle(
        ObterCapacidadesNaBancaQuery query,
        ResolvedorDoAtoDaBancaDoInep contextos,
        IVerificadorDeAcesso verificador,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(contextos);

        Result<IReadOnlyList<AtoAutorizadoDaBanca>> doProcesso = await contextos
            .ContextosAsync(query.ProcessoSeletivoId, cancellationToken)
            .ConfigureAwait(false);

        return doProcesso.IsFailure
            ? Result<CapacidadesNaBancaDto>.Failure(doProcesso.Error!)
            : await CapacidadesNosAtosDoInep
                .ConsultarAsync(verificador, query.ProcessoSeletivoId, doProcesso.Value!, cancellationToken)
                .ConfigureAwait(false);
    }
}
