namespace Unifesspa.UniPlus.Selecao.Application.Services.NotasDoEnem;

using Commands.NotasDoEnem;

using Domain.Entities;
using Domain.Errors;
using Domain.Interfaces;
using Domain.Leiautes;

using DTOs.NotasDoEnem;

using Kernel.Results;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;

/// <summary>Registra o envio pela versão divulgada e divide as inscrições em partes.</summary>
public sealed class GeracaoDoEnvioAoInep(ResolvedorDoEscopoDeNotasDoEnem escopos,
    IInscritosDaEdicaoDoEnem inscritos, IGeracaoDeEnvioAoInepRepository geracoes,
    IUserContext usuario, IResolvedorFusoInstitucional fuso)
{
    public async Task<Result<GeracaoDeEnvioDto>> GerarAsync(GerarEnvioAoInepCommand command,
        Result<ILeiauteDeArquivoDoInep> leiaute, DateTimeOffset agora, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(leiaute);
        Result<EscopoDeNotasDoEnem> escopo = await escopos.ResolverAsync(
            command.ProcessoSeletivoId, command.EtapaProcessoId, command.Edicao,
            command.AtoAutorizado.VersaoConfiguracaoId, exigeNotaDoEnem: true, cancellationToken).ConfigureAwait(false);
        List<FieldError> recusas = ConferirAsRecusas(escopo, leiaute, command.AtoAutorizado.Fase.FaseId, agora);
        return recusas.Count > 0 ? Result<GeracaoDeEnvioDto>.ValidationFailure(recusas)
            : await RegistrarAGeracaoAsync(command, leiaute.Value!, agora, cancellationToken).ConfigureAwait(false);
    }

    private List<FieldError> ConferirAsRecusas(Result<EscopoDeNotasDoEnem> escopo,
        Result<ILeiauteDeArquivoDoInep> leiaute, Guid faseId, DateTimeOffset agora)
    {
        List<FieldError> recusas = [.. escopo.Errors];
        DomainError? periodo = escopo.IsSuccess
            ? ResolvedorDoEscopoDeNotasDoEnem.ConferirPeriodoDaFase(escopo.Value!, faseId, agora) : null;
        if (periodo is not null) recusas.Add(new FieldError(null, periodo));
        recusas.AddRange(leiaute.Errors);
        DomainError? encerramento = escopo.IsSuccess
            ? ResolvedorDoEscopoDeNotasDoEnem.ConferirInscricoesEncerradas(escopo.Value!, agora, fuso) : null;
        if (encerramento is not null) recusas.Add(new FieldError(null, encerramento));
        return recusas;
    }

    private async Task<Result<GeracaoDeEnvioDto>> RegistrarAGeracaoAsync(GerarEnvioAoInepCommand command,
        ILeiauteDeArquivoDoInep leiaute, DateTimeOffset agora, CancellationToken cancellationToken)
    {
        IReadOnlyList<Guid> ids = await inscritos.ListarIdsDasInscricoesAsync(command.ProcessoSeletivoId, command.Edicao, cancellationToken).ConfigureAwait(false);
        if (ids.Count == 0)
        {
            return Result<GeracaoDeEnvioDto>.Failure(new DomainError(NotasDoEnemErrorCodes.EdicaoSemInscritos,
                "Nenhuma inscrição enviada escolheu esta edição, então não há CPF a enviar ao INEP."));
        }
        GeracaoDeEnvioAoInep geracao = GeracaoDeEnvioAoInep.Registrar(
            new(command.ProcessoSeletivoId, command.EtapaProcessoId, command.Edicao), command.AtoAutorizado.Origem, leiaute.Codigo, leiaute.Versao, leiaute.Hash,
            new(usuario.UserId ?? string.Empty, usuario.NomeCompleto, agora), ids);
        await geracoes.AdicionarAsync(geracao, cancellationToken).ConfigureAwait(false);
        return Result<GeracaoDeEnvioDto>.Success(GeracaoDeEnvioDto.De(geracao, []));
    }
}
