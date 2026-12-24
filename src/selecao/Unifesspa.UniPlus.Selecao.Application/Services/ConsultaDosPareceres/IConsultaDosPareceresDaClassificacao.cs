namespace Unifesspa.UniPlus.Selecao.Application.Services.ConsultaDosPareceres;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.DTOs.PareceresDaClassificacao;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;

/// <summary>O que a banca que avalia a classificação consulta antes e depois de dar os pareceres.</summary>
public interface IConsultaDosPareceresDaClassificacao
{
    /// <summary>Um registro por resultado da classificação que a fase da banca publica.</summary>
    internal Task<Result<IReadOnlyList<SituacaoDosPareceresDto>>> SituarAsync(Guid processoSeletivoId, AtoAutorizadoDaBanca ato, CancellationToken ct);

    internal Task<Result<PaginaDaConsulta<InscricaoComParecerDto>>> ListarAsync(PedidoDeConsulta pedido, CancellationToken ct);

    /// <summary>As mesmas inscrições de <see cref="ListarAsync"/>, só com o que as identifica.</summary>
    internal Task<Result<PaginaDaConsulta<IdentificadorDaInscricaoAvaliadaDto>>> ListarIdentificadoresAsync(PedidoDeConsulta pedido, CancellationToken ct);
}
