namespace Unifesspa.UniPlus.Selecao.Application.Services.Inscricoes;

using Commands.Inscricoes;

using Domain.Entities;
using Domain.Services;

using DTOs;

using Kernel.Results;

/// <summary>Fixa o instante e a versão do envio antes de ler as declarações do candidato.</summary>
public sealed class PreparacaoDoEnvioDaInscricao(
    PeriodoDaInscricaoResolver periodo,
    VersaoDaInscricaoResolver versao,
    ContextoDaVersaoFixadaResolver contexto,
    TimeProvider relogio)
{
    public async Task<Result<EnvioPreparado>> PrepararAsync(
        Inscricao inscricao, SubmeterInscricaoCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(inscricao);
        ArgumentNullException.ThrowIfNull(command);
        DateTimeOffset instante = relogio.GetUtcNow();
        DomainError? recusa = (await periodo.ConferirAsync(command.ProcessoSeletivoId, instante, cancellationToken).ConfigureAwait(false))?.Recusa;
        return recusa is not null
            ? Result<EnvioPreparado>.Failure(recusa)
            : await PrepararNaVersaoAsync(inscricao, command, instante, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<EnvioPreparado>> PrepararNaVersaoAsync(
        Inscricao inscricao, SubmeterInscricaoCommand command, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        // O corpo é lido antes de adotar a versão: a recusa dele não deixa a inscrição trocada de formulário nem com a revisão avançada.
        Result<CorpoDoRascunho> corpo = CorpoDoRascunho.De(command.Request);
        if (corpo.IsFailure)
        {
            return Result<EnvioPreparado>.ValidationFailure(corpo.Errors);
        }

        Result<ContextoDaVersaoFixada> fixado = await FixarAVersaoAsync(inscricao, command, cancellationToken).ConfigureAwait(false);
        return fixado.IsFailure
            ? Result<EnvioPreparado>.Failure(fixado.Error!)
            : Result<EnvioPreparado>.Success(new EnvioPreparado(inscricao, fixado.Value!, instante, command.Request,
                corpo.Value! with { Respostas = NumeroDaCinDoTitular.Aplicar(corpo.Value!.Respostas, inscricao.Formulario.Preenchimento.Respostas, fixado.Value!.Admitidas, inscricao.Titular) }));
    }

    private async Task<Result<ContextoDaVersaoFixada>> FixarAVersaoAsync(
        Inscricao inscricao, SubmeterInscricaoCommand command, CancellationToken cancellationToken)
    {
        Result adotada = await versao.AdotarAsync(inscricao, cancellationToken).ConfigureAwait(false);
        return adotada.IsFailure
            ? Result<ContextoDaVersaoFixada>.Failure(adotada.Error!)
            : await contexto.ResolverAsync(
                inscricao.Formulario.VersaoFormularioId, command.ProcessoSeletivoId,
                command.Request.OfertaCursoId, command.Request.OfertaCursoSegundaOpcaoId, cancellationToken).ConfigureAwait(false);
    }
}

/// <summary>As declarações recebidas, ligadas à versão fixada e ao instante que conferiu o período.</summary>
public sealed record EnvioPreparado(
    Inscricao Inscricao, ContextoDaVersaoFixada Contexto, DateTimeOffset Instante, InscricaoRequest Request, CorpoDoRascunho Recebido);
