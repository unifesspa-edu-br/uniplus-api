namespace Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos;

using Domain.Entities;
using Domain.Interfaces;
using Domain.ValueObjects;

using DTOs;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services;

/// <summary>
/// Handler da <see cref="ObterConformidadeLegalProcessoSeletivoQuery"/>: avalia pelo mesmo
/// <see cref="Commands.ProcessosSeletivos.ConferenciaDeConformidadeLegal.LevantarAsync"/> que o gate de congelamento —
/// <see cref="IObrigatoriedadeLegalRepository.ObterVigentesParaTipoProcessoAsync"/> +
/// <see cref="Domain.Services.AvaliadorConformidadeLegal.Avaliar"/> — para que a leitura pública e a
/// transição nunca divirjam (CA-16).
/// </summary>
/// <remarks>
/// Distingue 404 (processo inexistente) de 422 (não há data de referência de onde partir) —
/// mesmo contrato de erro de <see cref="ObterFormularioApresentadoQueryHandler"/>. Traduzir a
/// segunda condição em 404 diria que o processo não existe e esconderia a pendência que a
/// consulta deveria justamente antecipar.
/// <para>
/// A conferência do que a regra tem de ter para ser avaliada — forma do predicado e
/// existência das referências — entra aqui pelo mesmo motivo: a publicação recusa a
/// regra inavaliável, e sem repetir a conferência a consulta diria que o processo está
/// conforme instantes antes de o comando recusá-lo. A regra aparece reprovada, com o
/// motivo — reprovar é o que o avaliador faria se enxergasse o cadastro.
/// </para>
/// </remarks>
public static class ObterConformidadeLegalProcessoSeletivoQueryHandler
{
    public static async Task<Result<ConformidadeLegalProcessoSeletivoDto>> Handle(
        ObterConformidadeLegalProcessoSeletivoQuery query,
        IProcessoSeletivoRepository processoSeletivoRepository,
        ConsultaDaConformidadeLegal consulta,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(processoSeletivoRepository);
        ArgumentNullException.ThrowIfNull(consulta);

        ProcessoSeletivo? processo = await processoSeletivoRepository
            .ObterComConfiguracaoAsync(query.ProcessoSeletivoId, cancellationToken)
            .ConfigureAwait(false);

        return processo is null
            ? Result<ConformidadeLegalProcessoSeletivoDto>.Failure(AcessoAoProcesso.NaoEncontrado())
            : await ConsultarAsync(processo, query, consulta, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result<ConformidadeLegalProcessoSeletivoDto>> ConsultarAsync(
        ProcessoSeletivo processo, ObterConformidadeLegalProcessoSeletivoQuery query, ConsultaDaConformidadeLegal consulta, CancellationToken cancellationToken)
    {
        IdentidadeDoProcessoConferida identidade = processo.Identidade.Conferida();
        Result<DateOnly> dia = consulta.DiaDaConsulta(processo, identidade.OrigemCandidatos, query.DataReferencia, query.PeriodoInscricaoInformado);

        return dia.IsFailure
            ? Result<ConformidadeLegalProcessoSeletivoDto>.ValidationFailure(dia.Errors)
            : await consulta.AvaliarAsync(processo, identidade.TipoProcesso.Codigo, dia.Value, cancellationToken).ConfigureAwait(false);
    }
}
