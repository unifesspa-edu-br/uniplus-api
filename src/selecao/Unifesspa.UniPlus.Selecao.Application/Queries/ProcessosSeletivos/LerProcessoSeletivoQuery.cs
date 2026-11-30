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

/// <summary>
/// A configuração viva do processo é administrativa: traz blocos internos e, sob retificação, as edições da sessão que o
/// edital vigente ainda não tem. Quem não configura o processo na unidade dona recebe sempre um DTO montado só com a
/// identificação, e a localidade vem da versão que o certame divulgou — não da mais nova por tempo, que sob retificação ainda
/// não divulgada não tem publicidade. A montagem é por inclusão: campo novo do DTO nasce
/// vazio para esse leitor até alguém decidir expô-lo.
/// </summary>
public static class LerProcessoSeletivoQueryHandler
{
    private static readonly DomainError NaoEncontrado = AcessoAoProcesso.NaoEncontrado();

    public static async Task<Result<ProcessoSeletivoDto>> Handle(
        LerProcessoSeletivoQuery query,
        IProcessoSeletivoRepository processos,
        ICertameDivulgadoRepository certameDivulgado,
        IVerificadorDeAcesso verificador,
        IDadoCandidatoReader dadoCandidatoReader,
        IRegistroCodecsEnvelope registroCodecs,
        CancellationToken cancellationToken)
    {
        ValidarArgumentos(query, processos, certameDivulgado);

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
            : await LerIdentificacaoAsync(query.Id, certameDivulgado, processos, cancellationToken).ConfigureAwait(false);
    }

    private static void ValidarArgumentos(
        LerProcessoSeletivoQuery query, IProcessoSeletivoRepository processos, ICertameDivulgadoRepository certameDivulgado)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(processos);
        ArgumentNullException.ThrowIfNull(certameDivulgado);
    }

    private static async Task<Result<ProcessoSeletivoDto>> LerIdentificacaoAsync(
        Guid id, ICertameDivulgadoRepository certameDivulgado, IProcessoSeletivoRepository processos, CancellationToken cancellationToken)
    {
        ProcessoSeletivo? processo = await processos.ObterComConfiguracaoAsync(id, cancellationToken).ConfigureAwait(false);
        if (processo is null)
        {
            return Result<ProcessoSeletivoDto>.Failure(NaoEncontrado);
        }

        // Sem divulgação (ou com ela ilegível), o leitor recebe a identificação sem localidade, como sem versão.
        Result<VersaoDivulgada> divulgada = await VersaoDivulgadaResolver
            .ResolverAsync(id, certameDivulgado, processos, cancellationToken)
            .ConfigureAwait(false);

        return Result<ProcessoSeletivoDto>.Success(
            ProjecaoDoProcessoSeletivo.ProjetarIdentificacao(processo, LocalidadePublicada(divulgada.IsSuccess ? divulgada.Value!.Versao : null)));
    }

    // A localidade que a versão divulgada congelou. Envelope ausente ou ilegível, ou sem o bloco (versões antigas), devolve
    // o valor vazio: o leitor recebe a identificação sem localidade, nunca um erro nem a localidade da configuração viva.
    private static LocalidadeRegenteDto LocalidadePublicada(VersaoConfiguracao? vigente) =>
        EnvelopeDaVersao.Ler(vigente) is { } envelope
        && PrimitivasDaProjecao.TentarObjeto(envelope, "localidade", out JsonObject? localidade)
        && PrimitivasDaProjecao.TentarTexto(localidade, "codigoIbge", out string codigoIbge)
        && PrimitivasDaProjecao.TentarTexto(localidade, "nome", out string nome)
        && PrimitivasDaProjecao.TentarTexto(localidade, "uf", out string uf)
            ? new LocalidadeRegenteDto(codigoIbge, nome, uf)
            : new LocalidadeRegenteDto(string.Empty, string.Empty, string.Empty);
}
