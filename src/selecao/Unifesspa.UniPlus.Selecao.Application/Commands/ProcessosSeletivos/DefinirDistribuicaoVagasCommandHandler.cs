namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Domain.Entities;
using Domain.Interfaces;
using Domain.ValueObjects;

using DTOs;

using Kernel.Results;

using Queries.ProcessosSeletivos;

using Services;


using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Regras.Leituras;

/// <summary>
/// Handler do <see cref="DefinirDistribuicaoVagasCommand"/> (Story #773):
/// resolve cada oferta e regra de distribuição nos cadastros vivos do módulo
/// Configuração e no catálogo <c>regras_do_catalogo</c> (<see cref="ConfiguracaoDistribuicaoVagasResolver"/>,
/// ADR-0056), congela cada peça por valor (snapshot-copy, ADR-0061) e monta a
/// distribuição — as invariantes (percentual da reserva legal, referência demográfica, modalidades
/// federais, coerência de cada modalidade) são garantidas pelas factories do
/// domínio.
/// </summary>
public static class DefinirDistribuicaoVagasCommandHandler
{
    public static async Task<Result<IReadOnlyList<ConfiguracaoDistribuicaoVagasDto>>> Handle(
        DefinirDistribuicaoVagasCommand command, IProcessoSeletivoRepository processoSeletivoRepository, ConfiguracaoDistribuicaoVagasResolver resolvedor,
        IDadoCandidatoReader dadoCandidatoReader, IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(processoSeletivoRepository);

        Result<DistribuicaoDefinida> definido = await DefinirNoProcessoAsync(
            command, processoSeletivoRepository, resolvedor, dadoCandidatoReader, cancellationToken).ConfigureAwait(false);
        return definido.IsFailure
            ? Result<IReadOnlyList<ConfiguracaoDistribuicaoVagasDto>>.ValidationFailure(definido.Errors)
            : await PersistirAsync(definido.Value!, unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    // O processo com a distribuição definida e a quantidade de valores dos dados que as regras de aplicabilidade citam, lida
    // do mesmo catálogo que a definição já leu: a resposta mostra o operador pelo catálogo do rascunho, sem nova leitura.
    private sealed record DistribuicaoDefinida(ProcessoSeletivo Processo, QuantidadesDosDadosCitados Quantidades);

    // Agregado tracked (ObterParaMutacaoAsync): a nova coleção e suas filhas (Guid v7 já preenchido) são persistidas
    // por change detection. NÃO chamar DbSet.Update — marcaria os filhos novos como Modified, emitindo UPDATE de
    // linhas nunca inseridas.
    private static async Task<Result<IReadOnlyList<ConfiguracaoDistribuicaoVagasDto>>> PersistirAsync(
        DistribuicaoDefinida definida, IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(unitOfWork);

        await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
        return Result<IReadOnlyList<ConfiguracaoDistribuicaoVagasDto>>.Success(Persistida(definida));
    }

    private static async Task<Result<DistribuicaoDefinida>> DefinirNoProcessoAsync(
        DefinirDistribuicaoVagasCommand command,
        IProcessoSeletivoRepository processoSeletivoRepository,
        ConfiguracaoDistribuicaoVagasResolver resolvedor,
        IDadoCandidatoReader dadoCandidatoReader,
        CancellationToken cancellationToken)
    {
        Result<ProcessoSeletivo> processo = await ProcessoSeletivoEmEdicao
            .ObterAsync(processoSeletivoRepository, command.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);
        if (processo.IsFailure)
        {
            return Result<DistribuicaoDefinida>.Failure(processo.Error!);
        }

        ArgumentNullException.ThrowIfNull(resolvedor);

        Result<IReadOnlyList<ConfiguracaoDistribuicaoVagas>> resolvidas = await resolvedor
            .ResolverTodasAsync(command.DistribuicaoVagas, cancellationToken).ConfigureAwait(false);
        return resolvidas.IsFailure
            ? Result<DistribuicaoDefinida>.ValidationFailure(resolvidas.Errors)
            : await DefinirAsync(command, processo.Value!, resolvidas.Value!, dadoCandidatoReader, cancellationToken).ConfigureAwait(false);
    }

    // Uma modalidade retirada da oferta não pode deixar sem valor válido a condição viva sobre qualquer dado cujos
    // valores são modalidades — a fonte vem do catálogo, não do código.
    private static async Task<Result<DistribuicaoDefinida>> DefinirAsync(
        DefinirDistribuicaoVagasCommand command,
        ProcessoSeletivo processo,
        IReadOnlyList<ConfiguracaoDistribuicaoVagas> distribuicoes,
        IDadoCandidatoReader dadoCandidatoReader,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(dadoCandidatoReader);

        IReadOnlyList<DadoCandidatoView> catalogo = await dadoCandidatoReader.ListarAsync(cancellationToken).ConfigureAwait(false);
        Result definido = processo.DefinirDistribuicaoVagas(distribuicoes, VocabularioDeDados.ComValoresDeModalidade(catalogo));
        return definido.IsFailure
            ? Result<DistribuicaoDefinida>.ValidationFailure(definido.Errors)
            : Result<DistribuicaoDefinida>.Success(new(processo, QuantidadesDosDadosDoProcesso.DoCatalogo(catalogo)));
    }

    // Reprojeta do agregado (não da lista local): DefinirDistribuicaoVagas substitui a coleção inteira, então
    // processo.DistribuicaoVagas já reflete exatamente o que foi persistido — mesma projeção do GET, para o corpo
    // da resposta nunca divergir do que um GET mostraria em seguida.
    private static IReadOnlyList<ConfiguracaoDistribuicaoVagasDto> Persistida(DistribuicaoDefinida definida) =>
        ProjecaoDasVagas.ProjetarDistribuicoes(definida.Processo, definida.Quantidades);
}
