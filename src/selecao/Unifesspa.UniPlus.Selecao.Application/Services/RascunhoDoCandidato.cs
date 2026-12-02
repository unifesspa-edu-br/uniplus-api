namespace Unifesspa.UniPlus.Selecao.Application.Services;

using System.Text.Json;

using Abstractions;

using Domain.Entities;
using Domain.Interfaces;
using Domain.Services;
using Domain.ValueObjects;

using DTOs;

using Kernel.Domain.ValueObjects;
using Kernel.Results;

using Queries.ProcessosSeletivos;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;

/// <summary>
/// Monta o pedido do candidato para salvar a inscrição dele: a inscrição em rascunho, dentro do período, ligada à versão do
/// formulário em que está, com o corpo lido e a identidade das ocorrências de grupo conferida.
/// </summary>
public sealed class RascunhoDoCandidato(
    InscricaoAtivaDoCandidato inscricaoAtiva,
    PeriodoDaInscricaoResolver periodo,
    VersaoDaInscricaoResolver versao,
    ContextoDaVersaoFixadaResolver contexto,
    IResolvedorFusoInstitucional fuso,
    TimeProvider relogio,
    ICorrecaoPendenteRepository correcoesPendentes)
{
    public async Task<Result<PedidoDoRascunho>> PedidoAsync(
        Guid processoSeletivoId, InscricaoRequest request, IUserContext userContext, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        Result<InscricaoNoPeriodo> inscricao = await EditavelAsync(processoSeletivoId, userContext, cancellationToken).ConfigureAwait(false);
        if (inscricao.IsFailure)
        {
            return Result<PedidoDoRascunho>.ValidationFailure(inscricao.Errors);
        }

        // O corpo é lido antes de adotar a versão: a recusa dele não deixa a inscrição trocada de formulário nem com a revisão avançada.
        Result<CorpoDoRascunho> corpo = CorpoDoRascunho.De(request);
        return corpo.IsFailure
            ? Result<PedidoDoRascunho>.ValidationFailure(corpo.Errors)
            : await PedidoNaVersaoAsync(processoSeletivoId, request, inscricao.Value!, corpo.Value!, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<PedidoDoRascunho>> PedidoNaVersaoAsync(
        Guid processoSeletivoId, InscricaoRequest request, InscricaoNoPeriodo inscricao, CorpoDoRascunho corpo, CancellationToken cancellationToken)
    {
        Result<ContextoDaVersaoFixada> contexto = await ContextoDaVersaoAsync(processoSeletivoId, request, inscricao.Inscricao, cancellationToken).ConfigureAwait(false);
        if (contexto.IsFailure) return Result<PedidoDoRascunho>.ValidationFailure(contexto.Errors);
        CorrecoesDaInscricao? correcoes = inscricao.Inscricao.EhRascunho ? null
            : await correcoesPendentes.ObterDaInscricaoAsync(inscricao.Inscricao.Id, cancellationToken).ConfigureAwait(false);
        Result<PedidoDoRascunho> pedido = PedidoDoCorpo(corpo, inscricao, contexto.Value!, correcoes);
        return pedido.IsFailure ? pedido : ComAIdentidadeDasOcorrenciasConferida(pedido.Value!);
    }

    private async Task<Result<InscricaoNoPeriodo>> EditavelAsync(Guid processoSeletivoId, IUserContext userContext, CancellationToken cancellationToken)
    {
        Result<Inscricao> inscricao = await inscricaoAtiva.ObterAsync(processoSeletivoId, userContext, "salvar a inscrição", cancellationToken).ConfigureAwait(false);
        if (inscricao.IsFailure)
        {
            return Result<InscricaoNoPeriodo>.ValidationFailure(inscricao.Errors);
        }

        DomainError? cancelada = inscricao.Value!.ConferirNaoCancelada();
        if (cancelada is not null) return Result<InscricaoNoPeriodo>.Failure(cancelada);
        DateTimeOffset instante = relogio.GetUtcNow();
        DomainError? recusa = inscricao.Value!.EhRascunho
            ? (await periodo.ConferirAsync(processoSeletivoId, instante, cancellationToken).ConfigureAwait(false))?.Recusa
            : null;
        return recusa is null ? Result<InscricaoNoPeriodo>.Success(new InscricaoNoPeriodo(inscricao.Value!, instante)) : Result<InscricaoNoPeriodo>.Failure(recusa);
    }

    private async Task<Result<ContextoDaVersaoFixada>> ContextoDaVersaoAsync(
        Guid processoSeletivoId, InscricaoRequest request, Inscricao inscricao, CancellationToken cancellationToken)
    {
        Result adotada = inscricao.EhRascunho ? await versao.AdotarAsync(inscricao, cancellationToken).ConfigureAwait(false) : Result.Success();
        return adotada.IsFailure
            ? Result<ContextoDaVersaoFixada>.ValidationFailure(adotada.Errors)
            : await contexto.ResolverAsync(inscricao.Formulario.VersaoFormularioId, processoSeletivoId, request.OfertaCursoId, request.OfertaCursoSegundaOpcaoId, cancellationToken).ConfigureAwait(false);
    }

    private Result<PedidoDoRascunho> PedidoDoCorpo(CorpoDoRascunho corpo, InscricaoNoPeriodo inscricao, ContextoDaVersaoFixada contexto, CorrecoesDaInscricao? correcoes)
    {
        Result<TimeZoneInfo> fusoInstitucional = fuso.Resolver();
        if (fusoInstitucional.IsFailure)
        {
            return Result<PedidoDoRascunho>.ValidationFailure(fusoInstitucional.Errors);
        }

        return Result<PedidoDoRascunho>.Success(new PedidoDoRascunho(
            inscricao.Inscricao, contexto, new EnvioDasRespostas(inscricao.Instante, fusoInstitucional.Value!),
            corpo with { Respostas = NumeroDaCinDoTitular.Aplicar(corpo.Respostas, (correcoes is null ? inscricao.Inscricao : inscricao.Inscricao.ComAsCorrecoes(correcoes)).Formulario.Preenchimento.Respostas, contexto.Admitidas, inscricao.Inscricao.Titular) })
        { Correcoes = correcoes });
    }

    /// <summary>
    /// A ocorrência de grupo com id repetido ou em branco não se avalia: a identidade da ocorrência é o que a avaliação do
    /// formulário exige, e sem ela a avaliação lança. A recusa é a mesma do envio e vem do domínio, só a de identidade; as
    /// demais recusas de forma seguem o curso de antes, na gravação, depois da precondição de versão.
    /// </summary>
    private static Result<PedidoDoRascunho> ComAIdentidadeDasOcorrenciasConferida(PedidoDoRascunho pedido)
    {
        IReadOnlyList<FieldError> repetidas = PreenchimentoDoCandidato.RecusasDaIdentidadeDasOcorrencias(pedido.Corpo.Grupos, pedido.Contexto.Admitidas);
        return repetidas.Count > 0 ? Result<PedidoDoRascunho>.ValidationFailure(repetidas) : Result<PedidoDoRascunho>.Success(pedido);
    }
}
