namespace Unifesspa.UniPlus.Selecao.Application.Queries.CadastrosDaBanca;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.PreAnalise;

public static class ListarPreAnalisesDoConvocadoQueryHandler
{
    public static Task<Result<IReadOnlyList<PreAnaliseDoConvocadoDto>>> Handle(ListarPreAnalisesDoConvocadoQuery query,
        ConsultaDasPreAnalisesDoConvocado consulta, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(consulta);
        return consulta.ListarAsync(query, cancellationToken);
    }
}
