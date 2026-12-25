namespace Unifesspa.UniPlus.Selecao.Application.Queries.DocumentosDoResultado;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;

using Wolverine.Attributes;

/// <summary>Confere o que impede publicar o resultado. A permissão de publicar os documentos da fase já foi decidida por quem chama.</summary>
public static class ObterImpedimentosDaPublicacaoQueryHandler
{
    [NonTransactional]
    public static async Task<Result<ImpedimentosDaPublicacaoDoResultadoDto>> Handle(ObterImpedimentosDaPublicacaoQuery query,
        AcessoAosArquivosDoResultado acesso, ConsultaDosImpedimentosDaPublicacao consulta, TimeProvider relogio, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(acesso);
        ArgumentNullException.ThrowIfNull(consulta);
        ArgumentNullException.ThrowIfNull(relogio);
        bool contaPodeAbrirArquivos = await acesso.PodeAsync(query.Item.Fase, query.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);
        return await consulta.ObterAsync(query, contaPodeAbrirArquivos, relogio.GetUtcNow(), cancellationToken).ConfigureAwait(false);
    }
}
