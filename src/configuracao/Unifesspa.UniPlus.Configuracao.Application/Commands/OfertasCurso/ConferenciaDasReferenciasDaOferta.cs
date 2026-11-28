namespace Unifesspa.UniPlus.Configuracao.Application.Commands.OfertasCurso;

using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Governance.Contracts;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// Confere que o curso e o local de uma oferta nova existem vivos e congela a unidade ofertante por cópia (ADR-0061): a
/// unidade é lida viva pelo leitor entre módulos (ADR-0056), e sem identidade viva não há o que congelar. O filtro global de
/// exclusão lógica já exclui os removidos, então inexistente e removido caem no mesmo erro. As três conferências rodam
/// juntas e a resposta acumula todas as recusas (ADR-0125, item 5).
/// </summary>
public sealed class ConferenciaDasReferenciasDaOferta(
    ICursoRepository cursoRepository,
    ILocalOfertaRepository localOfertaRepository,
    IUnidadeReader unidadeReader)
{
    /// <summary>
    /// Confere os três identificadores juntos: o omitido ou nulo é recusado como obrigatório no próprio campo, e o
    /// informado é buscado mesmo quando outro falta ou a declaração da oferta tem recusa.
    /// </summary>
    public async Task<Result<UnidadeOfertante>> ConferirAsync(
        Guid? cursoId, Guid? localOfertaId, Guid? unidadeOfertanteOrigemId, CancellationToken cancellationToken)
    {
        FieldError? recusaDoCurso = await RecusaDoCursoAsync(cursoId, cancellationToken).ConfigureAwait(false);
        FieldError? recusaDoLocal = await RecusaDoLocalAsync(localOfertaId, cancellationToken).ConfigureAwait(false);
        UnidadeView? unidade = await LerUnidadeAsync(unidadeOfertanteOrigemId, cancellationToken).ConfigureAwait(false);
        FieldError? recusaDaUnidade = unidadeOfertanteOrigemId is null
            ? Obrigatorio("unidadeOfertanteOrigemId", "Informe a unidade ofertante de origem.")
            : RecusaDaUnidade(unidade);

        FieldError[] recusas = [.. new[] { recusaDoCurso, recusaDoLocal, recusaDaUnidade }.OfType<FieldError>()];

        // O tipo da visão já é a string estável do contrato, desacoplada do enum interno de Organização: congela como veio.
        return recusas.Length > 0
            ? Result<UnidadeOfertante>.ValidationFailure(recusas)
            : UnidadeOfertante.Criar(unidade!.Id, unidade.Sigla, unidade.Nome, unidade.Tipo);
    }

    private async Task<UnidadeView?> LerUnidadeAsync(Guid? unidadeOfertanteOrigemId, CancellationToken cancellationToken) =>
        unidadeOfertanteOrigemId is { } id
            ? await unidadeReader.ObterPorIdAsync(id, cancellationToken).ConfigureAwait(false)
            : null;

    private async Task<FieldError?> RecusaDoCursoAsync(Guid? cursoId, CancellationToken cancellationToken)
    {
        if (cursoId is null)
        {
            return Obrigatorio("cursoId", "Informe o curso da oferta.");
        }

        return await cursoRepository.ObterPorIdParaLeituraAsync(cursoId.Value, cancellationToken).ConfigureAwait(false) is null
            ? Recusa("cursoId", OfertaCursoErrorCodes.CursoInexistenteOuRemovido, "Curso inexistente ou removido — a oferta exige um curso vivo.")
            : null;
    }

    private async Task<FieldError?> RecusaDoLocalAsync(Guid? localOfertaId, CancellationToken cancellationToken)
    {
        if (localOfertaId is null)
        {
            return Obrigatorio("localOfertaId", "Informe o local de oferta.");
        }

        return await localOfertaRepository.ObterPorIdParaLeituraAsync(localOfertaId.Value, cancellationToken).ConfigureAwait(false) is null
            ? Recusa("localOfertaId", OfertaCursoErrorCodes.LocalOfertaInexistenteOuRemovido, "Local de oferta inexistente ou removido — a oferta exige um local vivo.")
            : null;
    }

    private static FieldError? RecusaDaUnidade(UnidadeView? unidade) =>
        unidade is null
            ? Recusa(
                "unidadeOfertanteOrigemId",
                OfertaCursoErrorCodes.UnidadeOfertanteInexistente,
                "Unidade ofertante inexistente ou removida — não há identidade viva para congelar.")
            : null;

    private static FieldError Recusa(string campo, string codigo, string mensagem) =>
        new(campo, new DomainError(codigo, mensagem));

    private static FieldError Obrigatorio(string campo, string mensagem) =>
        Recusa(campo, CodigosDeValidacao.Obrigatorio, mensagem);
}
