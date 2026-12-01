namespace Unifesspa.UniPlus.Selecao.Application.Services.Inscricoes;

using Domain.Entities;
using Domain.Interfaces;
using Domain.ValueObjects;

using Kernel.Domain.ValueObjects;
using Kernel.Results;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;

/// <summary>Prepara a inscrição nova na versão divulgada, dentro do período publicado.</summary>
public sealed class InicioDaInscricao(
    IInscricaoRepository inscricoes,
    ICertameDivulgadoRepository certames,
    IProcessoSeletivoRepository processos,
    PeriodoDaInscricaoResolver periodo,
    IUserContext usuario,
    TimeProvider timeProvider,
    IRegistroCodecsEnvelope registroCodecs)
{
    public async Task<Result<Inscricao>> IniciarAsync(Guid processoId, Cpf cpf, CancellationToken cancellationToken)
    {
        Result<VersaoDivulgada> divulgada = await VersaoDivulgadaResolver.ResolverAsync(processoId, certames, processos, cancellationToken).ConfigureAwait(false);
        if (divulgada.IsFailure)
        {
            return Result<Inscricao>.Failure(divulgada.Error!);
        }
        return await IniciarNaVersaoAsync(processoId, cpf, divulgada.Value!.Versao, cancellationToken).ConfigureAwait(false);
    }

    // A configuração divulgada é aberta uma vez só: o período e as respostas admitidas saem da mesma leitura,
    // e todos os erros dessa leitura chegam a quem pediu.
    private async Task<Result<Inscricao>> IniciarNaVersaoAsync(Guid processoId, Cpf cpf, VersaoConfiguracao versao, CancellationToken cancellationToken)
    {
        Result<EnvelopeReidratado> envelope = ContextoDaVersaoFixadaResolver.Reidratar(versao, registroCodecs);
        if (envelope.IsFailure)
        {
            return Result<Inscricao>.ValidationFailure(envelope.Errors);
        }
        return periodo.Conferir(envelope.Value!, timeProvider.GetUtcNow())?.Recusa is { } recusa
            ? Result<Inscricao>.Failure(recusa)
            : await CriarAsync(processoId, cpf, versao.Id, envelope.Value!, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<Inscricao>> CriarAsync(Guid processoId, Cpf cpf, Guid versaoId, EnvelopeReidratado envelope, CancellationToken cancellationToken)
    {
        RespostasAdmitidas admitidas = ContextoDaVersaoFixadaResolver.Admitidas(envelope.Configuracao);
        Result<Inscricao> criada = Inscricao.Iniciar(processoId, cpf, usuario.UserId ?? string.Empty, usuario.Issuer ?? string.Empty, versaoId, admitidas);
        if (criada.IsSuccess)
        {
            await inscricoes.AdicionarAsync(criada.Value!, cancellationToken).ConfigureAwait(false);
        }
        return criada;
    }
}
