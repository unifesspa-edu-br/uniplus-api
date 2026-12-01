namespace Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos;

using System.Text.Json.Nodes;

using Abstractions;

using Domain.Entities;
using Domain.Errors;
using Domain.Interfaces;

using DTOs;

using Services;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// A leitura do processo por quem o consulta: o que <see cref="ObterProcessoSeletivoQuery"/> devolve, menos o que ainda
/// não foi publicado para quem não configura o processo. Processo inexistente recusa com o erro de processo não encontrado.
/// </summary>
public sealed record LerProcessoSeletivoQuery(Guid Id) : IQuery<Result<ProcessoSeletivoDto>>;

public static class LerProcessoSeletivoQueryHandler
{
    private static readonly DomainError NaoEncontrado = AcessoAoProcesso.NaoEncontrado();

    public static async Task<Result<ProcessoSeletivoDto>> Handle(
        LerProcessoSeletivoQuery query,
        IProcessoSeletivoRepository processos,
        IVerificadorDeAcesso verificador,
        IDadoCandidatoReader dadoCandidatoReader,
        IRegistroCodecsEnvelope registroCodecs,
        CancellationToken cancellationToken)
    {
        ValidarArgumentos(query, processos);

        EstadoDoProcesso? estado = await processos.ObterEstadoAsync(query.Id, cancellationToken).ConfigureAwait(false);
        if (estado is null)
        {
            return Result<ProcessoSeletivoDto>.Failure(NaoEncontrado);
        }

        bool configura = await AcessoAoProcesso.ConfiguraAsync(verificador, estado.UnidadeId, query.Id, cancellationToken).ConfigureAwait(false);
        return configura
            ? await ObterProcessoSeletivoQueryHandler
                .Handle(new ObterProcessoSeletivoQuery(query.Id), processos, dadoCandidatoReader, registroCodecs, cancellationToken)
                .ConfigureAwait(false)
            : await LerIdentificacaoAsync(query.Id, processos, cancellationToken).ConfigureAwait(false);
    }

    private static void ValidarArgumentos(
        LerProcessoSeletivoQuery query, IProcessoSeletivoRepository processos)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(processos);
    }

    private static async Task<Result<ProcessoSeletivoDto>> LerIdentificacaoAsync(
        Guid id, IProcessoSeletivoRepository processos, CancellationToken cancellationToken)
    {
        ProcessoSeletivo? processo = await processos.ObterComConfiguracaoAsync(id, cancellationToken).ConfigureAwait(false);
        if (processo is null)
        {
            return Result<ProcessoSeletivoDto>.Failure(NaoEncontrado);
        }

        VersaoConfiguracao? versao = await processos.ObterVersaoAtualAsync(id, cancellationToken).ConfigureAwait(false);

        return Result<ProcessoSeletivoDto>.Success(
            ProjecaoDoProcessoSeletivo.ProjetarIdentificacao(processo, LocalidadePublicada(versao)));
    }

    private static LocalidadeRegenteDto LocalidadePublicada(VersaoConfiguracao? vigente) =>
        EnvelopeDaVersao.Ler(vigente) is { } envelope
        && PrimitivasDaProjecao.TentarObjeto(envelope, "localidade", out JsonObject? localidade)
        && PrimitivasDaProjecao.TentarTexto(localidade, "codigoIbge", out string codigoIbge)
        && PrimitivasDaProjecao.TentarTexto(localidade, "nome", out string nome)
        && PrimitivasDaProjecao.TentarTexto(localidade, "uf", out string uf)
            ? new LocalidadeRegenteDto(codigoIbge, nome, uf)
            : new LocalidadeRegenteDto(string.Empty, string.Empty, string.Empty);
}
