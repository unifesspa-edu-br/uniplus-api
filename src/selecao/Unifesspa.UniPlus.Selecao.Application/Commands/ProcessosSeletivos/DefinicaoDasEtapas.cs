namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Abstractions;

using Domain.Entities;
using Domain.Interfaces;
using Domain.MotivosDeDecisao;
using Domain.ProcessosSeletivos.Bancas;

using Kernel.Results;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Publicacoes.Contracts;

/// <summary>
/// Define as etapas do processo em duas passadas (ADR-0125). A primeira confere o payload inteiro —
/// forma, caráter, avaliação — sem mutar nada; em caso de recusa, também confere os papéis das bancas independentes.
/// Só se a primeira vier limpa a segunda reconcilia as etapas, declara
/// os filhos de cada uma, entrega a coleção ao agregado e leva junto os motivos das etapas que saem
/// (<see cref="MotivosDosLugaresQueSaem"/>). A segunda passada muta instâncias rastreadas, e por isso quem chama
/// descarta as alterações quando ela recusa: sem o descarte o <c>SaveChanges</c> persistiria a mutação parcial mesmo
/// com a coleção recusada.
/// </summary>
public sealed class DefinicaoDasEtapas(
    CadastrosDasEtapas cadastros,
    ITipoAtoPublicadoReader tipoAtoPublicadoReader,
    IProcessoSeletivoRepository processoSeletivoRepository,
    IRegistroCodecsEnvelope registroCodecs,
    MotivosDosLugaresQueSaem motivosDosLugaresQueSaem)
{
    internal async Task<Result> DefinirAsync(
        ProcessoSeletivo processo, DefinirEtapasCommand command, DateOnly hoje, CancellationToken cancellationToken)
    {
        Result payload = EscritaDasEtapasDoProcesso.Conferir(command.Etapas);
        if (payload.IsFailure)
        {
            return await AcrescentarPapeisAsync(NovaEdicao(processo, command, hoje), payload, cancellationToken).ConfigureAwait(false);
        }

        LugaresDaDecisao lugaresAntes = LugaresDaDecisao.Das(processo.CronogramaFases, processo.Etapas);
        Result substituida = await SubstituirAsync(NovaEdicao(processo, command, hoje), cancellationToken).ConfigureAwait(false);
        if (substituida.IsSuccess)
        {
            await motivosDosLugaresQueSaem.RetirarAsync(processo, lugaresAntes, cancellationToken).ConfigureAwait(false);
        }

        return substituida;
    }

    private EdicaoDasEtapas NovaEdicao(ProcessoSeletivo processo, DefinirEtapasCommand command, DateOnly hoje) =>
        new(
            processo,
            command,
            cadastros,
            new AtosConsultadosNaEdicao(tipoAtoPublicadoReader, processoSeletivoRepository, registroCodecs, command.ProcessoSeletivoId, hoje));

    private static async Task<Result> SubstituirAsync(EdicaoDasEtapas edicao, CancellationToken cancellationToken)
    {
        await edicao.Cadastros.ModalidadesDaConvocacao
            .LerAsync(edicao.Command.Etapas.SelectMany(static etapa => etapa.Bancas).Select(static banca => banca.ModalidadesDaConvocacao), cancellationToken)
            .ConfigureAwait(false);
        Result<List<EtapaConferida>> conferidas = await ConferirContraOsCadastrosAsync(edicao, cancellationToken).ConfigureAwait(false);
        return conferidas.IsFailure
            ? await AcrescentarPapeisAsync(edicao, Result.ValidationFailure(conferidas.Errors), cancellationToken).ConfigureAwait(false)
            : await AplicarAsync(edicao, conferidas.Value!, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result> AcrescentarPapeisAsync(EdicaoDasEtapas edicao, Result anterior, CancellationToken cancellationToken)
    {
        IReadOnlyList<FieldError> papeis = await new PapeisDasBancasNasEtapas(edicao.Cadastros, edicao.Processo)
            .ConferirAsync(edicao.Command.Etapas, cancellationToken).ConfigureAwait(false);
        return Result.ValidationFailure([.. anterior.Errors, .. papeis]);
    }

    private static async Task<Result<List<EtapaConferida>>> ConferirContraOsCadastrosAsync(
        EdicaoDasEtapas edicao, CancellationToken cancellationToken)
    {
        Dictionary<Guid, EtapaProcesso> existentes = edicao.Processo.Etapas.ToDictionary(e => e.Id);
        List<EtapaConferida> declaradas = [.. edicao.Command.Etapas.Select(etapa => EtapaConferida.De(etapa, existentes))];
        Result<List<EtapaConferida>> comCarater = await new ConferenciaDoTipoEDoCaraterDasEtapas(edicao.Cadastros.TiposDeEtapa)
            .ConferirAsync(declaradas, cancellationToken).ConfigureAwait(false);
        return comCarater.IsFailure
            ? comCarater
            : await new ConferenciaDaAvaliacaoDasEtapas(edicao.Cadastros.Regras)
                .ConferirAsync(comCarater.Value!, cancellationToken).ConfigureAwait(false);
    }

    // O fechamento do ciclo acumula uma violação por matéria aberta, cada uma com o campo que a localiza; propagar o
    // lote preserva esses campos. O catálogo ilegível interrompe na etapa em que ocorre, levando as recusas das etapas anteriores.
    private static async Task<Result> AplicarAsync(
        EdicaoDasEtapas edicao, IReadOnlyList<EtapaConferida> conferidas, CancellationToken cancellationToken)
    {
        Result<List<EtapaProcesso>> etapas = MontagemDasEtapas.Montar(conferidas);
        if (etapas.IsFailure)
        {
            return Result.ValidationFailure(etapas.Errors);
        }

        Result<ConferenciasDasBancasPorChave> declaradas = await DeclararFilhosAsync(edicao, etapas.Value!, DeclaracaoDosFilhos(edicao, etapas.Value!), cancellationToken).ConfigureAwait(false);
        if (declaradas.IsFailure)
        {
            return Result.ValidationFailure(declaradas.Errors);
        }

        Result definidas = edicao.Processo.DefinirEtapas(etapas.Value!, declaradas.Value!);
        return definidas.IsFailure ? Result.ValidationFailure(definidas.Errors) : definidas;
    }

    private static async Task<Result<ConferenciasDasBancasPorChave>> DeclararFilhosAsync(
        EdicaoDasEtapas edicao, List<EtapaProcesso> etapas, DeclaracaoDosFilhosDasEtapas declaracao, CancellationToken cancellationToken)
    {
        List<FieldError> recusas = [];
        List<ConferenciaDaBancaDeclarada> conferencias = [];
        for (int indice = 0; indice < etapas.Count; indice++)
        {
            Result<FilhosDaEtapaDeclarados> doFilho = await declaracao.DeclararAsync(etapas[indice], edicao.Command.Etapas[indice], cancellationToken).ConfigureAwait(false);
            if (doFilho.IsFailure)
                return Result<ConferenciasDasBancasPorChave>.ValidationFailure([.. recusas, .. EscritaDasEtapasDoProcesso.ComIndice(doFilho.Errors, indice)]);

            recusas.AddRange(EscritaDasEtapasDoProcesso.ComIndice(doFilho.Value!.Recusas, indice));
            conferencias.AddRange(doFilho.Value.Conferencias);
        }

        return recusas.Count > 0 ? Result<ConferenciasDasBancasPorChave>.ValidationFailure(recusas)
            : Result<ConferenciasDasBancasPorChave>.Success(new(conferencias));
    }

    private static DeclaracaoDosFilhosDasEtapas DeclaracaoDosFilhos(EdicaoDasEtapas edicao, List<EtapaProcesso> etapas) =>
        new(
            new DeclaracaoDosProdutosDaEtapa(edicao.Atos),
            new DeclaracaoDasBancasDaEtapa(edicao.Cadastros.TiposDeBanca, edicao.Cadastros.ModalidadesDaConvocacao, ChavesDasBancasNaEdicao.DasEtapas(edicao.Processo, edicao.Command.Etapas), edicao.Cadastros.Catalogos, edicao.Processo),
            new DeclaracaoDosRecursosDaEtapa(edicao.Atos, edicao.Cadastros.Regras, etapas.Exists(static e => e.DeclaraNotaDoEnem)),
            edicao.Cadastros.Unidades);

    private sealed record EdicaoDasEtapas(
        ProcessoSeletivo Processo, DefinirEtapasCommand Command, CadastrosDasEtapas Cadastros, AtosConsultadosNaEdicao Atos);
}
