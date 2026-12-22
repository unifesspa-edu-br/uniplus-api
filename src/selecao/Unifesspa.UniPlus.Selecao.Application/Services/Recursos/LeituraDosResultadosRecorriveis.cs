namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Lê os resultados do processo que abriram prazo de recurso, cada um com a versão do edital que rege o prazo.</summary>
public sealed class LeituraDosResultadosRecorriveis(
    IPrazoDeRecursoRepository prazos, IAtoDoProcessoRepository atos, IProcessoSeletivoRepository processos, IRegistroCodecsEnvelope codecs)
{
    public async Task<Result<ResultadoRecorrivel>> ObterAsync(Guid processoSeletivoId, Guid prazoId, CancellationToken cancellationToken)
    {
        PrazoDeRecurso? prazo = await prazos.ObterDoProcessoAsync(processoSeletivoId, prazoId, cancellationToken).ConfigureAwait(false);
        if (prazo is null)
        {
            return Result<ResultadoRecorrivel>.Failure(new DomainError(
                RecursoErrorCodes.PrazoNaoEncontrado, "Não há recurso aberto para este resultado neste processo seletivo."));
        }

        Result<IReadOnlyList<ResultadoRecorrivel>> lidos = await LerAsync(processoSeletivoId, [prazo], cancellationToken).ConfigureAwait(false);

        return lidos.IsFailure ? Result<ResultadoRecorrivel>.Failure(lidos.Error!) : Result<ResultadoRecorrivel>.Success(lidos.Value![0]);
    }

    /// <summary>Todos os prazos abertos no processo, inclusive os encerrados, do primeiro resultado publicado ao último.</summary>
    public async Task<Result<IReadOnlyList<ResultadoRecorrivel>>> ListarAsync(Guid processoSeletivoId, CancellationToken cancellationToken)
    {
        IReadOnlyList<PrazoDeRecurso> abertos = await prazos.ListarDoProcessoAsync(processoSeletivoId, cancellationToken).ConfigureAwait(false);

        return abertos.Count == 0
            ? Result<IReadOnlyList<ResultadoRecorrivel>>.Success([])
            : await LerAsync(processoSeletivoId, abertos, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<IReadOnlyList<ResultadoRecorrivel>>> LerAsync(
        Guid processoSeletivoId, IReadOnlyList<PrazoDeRecurso> abertos, CancellationToken cancellationToken)
    {
        Dictionary<Guid, AtoDoProcesso> atosDoProcesso = (await atos.ListarDoProcessoAsync(processoSeletivoId, cancellationToken).ConfigureAwait(false))
            .ToDictionary(static ato => ato.Id);
        Dictionary<Guid, VersaoConfiguracao> versoes = (await processos
            .ObterVersoesPorIdsAsync([.. abertos.Select(static prazo => prazo.VersaoConfiguracaoId).Distinct()], cancellationToken).ConfigureAwait(false))
            .ToDictionary(static versao => versao.Id);

        return Montar(abertos, atosDoProcesso, versoes);
    }

    private Result<IReadOnlyList<ResultadoRecorrivel>> Montar(
        IReadOnlyList<PrazoDeRecurso> abertos, Dictionary<Guid, AtoDoProcesso> atosDoProcesso, Dictionary<Guid, VersaoConfiguracao> versoes)
    {
        List<ResultadoRecorrivel> resultados = [];
        foreach (PrazoDeRecurso prazo in abertos.OrderBy(static prazo => prazo.InicioDaAdmissao).ThenBy(static prazo => prazo.Id))
        {
            VersaoConfiguracao versao = versoes[prazo.VersaoConfiguracaoId];
            Result<EnvelopeReidratado> envelope = ContextoDaVersaoFixadaResolver.Reidratar(versao, codecs);
            if (envelope.IsFailure)
            {
                return Result<IReadOnlyList<ResultadoRecorrivel>>.Failure(envelope.Error!);
            }

            resultados.Add(Montar(prazo, atosDoProcesso[prazo.AtoId], versao, envelope.Value!));
        }

        return Result<IReadOnlyList<ResultadoRecorrivel>>.Success(resultados);
    }

    // O prazo só se abre para o item que tem recurso, e a publicação do edital exige que o recurso indique um formulário do processo.
    private static ResultadoRecorrivel Montar(PrazoDeRecurso prazo, AtoDoProcesso ato, VersaoConfiguracao versao, EnvelopeReidratado envelope)
    {
        ConfiguracaoPublicada configuracao = envelope.Configuracao;
        string? chave = ato.PublicacaoComContexto?.Item.Chave ?? ato.ItemDoEdital;
        Guid itemId = IdentidadeDoItemDoEdital.Dos(configuracao.Cronograma.CronogramaFases, configuracao.Avaliacao.Etapas)
            .Single(item => string.Equals(item.Value.Chave, chave, StringComparison.Ordinal)).Key;
        RecursoContraOResultado recurso = RecursoContraOResultado.Do(configuracao, itemId)
            ?? throw new InvalidOperationException($"O prazo de recurso {prazo.Id} é de um item sem recurso na versão {versao.Id}.");
        FormularioProcesso formulario = configuracao.Coleta.Formularios.Single(f => f.Codigo == recurso.Parametros.FormularioCodigo);

        return new ResultadoRecorrivel(prazo, ato, versao, envelope, recurso, formulario);
    }
}
