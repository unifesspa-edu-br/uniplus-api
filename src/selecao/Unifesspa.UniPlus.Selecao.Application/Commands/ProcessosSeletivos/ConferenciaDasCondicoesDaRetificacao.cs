namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Domain.Entities;
using Domain.ProcessosSeletivos.LeituraDoDocumento;
using Domain.ProcessosSeletivos.Retificacao;
using Domain.ValueObjects;

using Kernel.Results;

using Services;
using Services.DocumentoDaConfiguracao;
using Services.Retificacao;

/// <summary>
/// O que a retificação confere sobre o que o processo já fez e o documento mudou: as diferenças que a retificação ainda não aceita
/// (apontadas no documento enviado) e as recusas das regras de prazo e do ciclo recursal aberto (no caminho padrão da
/// configuração, que quem monta a resposta converte em ponteiro do documento enviado) e as do ciclo novo (sem campo ou no item
/// do pedido, que não são caminho do documento e por isso não se convertem).
/// </summary>
internal sealed record CondicoesConferidas(IReadOnlyList<FieldError> Alteracoes, IReadOnlyList<FieldError> Prazos, IReadOnlyList<FieldError> CiclosNovos)
{
    internal DeclaracoesAusentesEmFasesProtegidas DeclaracoesAusentes { get; init; } = DeclaracoesAusentesEmFasesProtegidas.Nenhuma();

    internal IReadOnlyList<MotivoComLugar> MotivosQueSaem { get; init; } = [];

    /// <summary>Nada a conferir: a operação não é uma retificação.</summary>
    public static CondicoesConferidas Nenhuma { get; } = new([], [], []);
}

public sealed class ConferenciaDasCondicoesDaRetificacao(LeituraDosDadosDaExecucao dados, ComparacaoComAVersaoBase comparacao)
{
    internal Task<CondicoesConferidas> ConferirAsync(
        ProcessoSeletivo processo, RetificacaoPeloDocumento origem, InstanteDoComando instante, CancellationToken cancellationToken)
        => origem.Base.VersaoReidratada.IsSuccess
            ? ConferirContraAVersaoVigenteAsync(processo, origem, instante, cancellationToken)
            : Task.FromResult(new CondicoesConferidas(AlteracoesAceitasNaRetificacao.Conferir(origem.Documento.Alteracoes, null), [], []));

    private async Task<CondicoesConferidas> ConferirContraAVersaoVigenteAsync(
        ProcessoSeletivo processo, RetificacaoPeloDocumento origem, InstanteDoComando instante, CancellationToken cancellationToken)
    {
        ConfiguracaoPublicada daBase = origem.Base.VersaoReidratada.Value!.Configuracao;
        DadosDaExecucao lidos = await dados.LerAsync(processo.Id, daBase, instante.Instante, cancellationToken).ConfigureAwait(false);
        return ConferirContraAVersao(processo, origem, daBase, lidos);
    }

    private CondicoesConferidas ConferirContraAVersao(ProcessoSeletivo processo, RetificacaoPeloDocumento origem,
        ConfiguracaoPublicada daBase, DadosDaExecucao lidos)
    {
        AndamentoDasFases andamento = new(daBase.Cronograma.CronogramaFases, daBase.Avaliacao.Etapas, lidos);

        IReadOnlyList<FieldError> prazos = ConferenciaDosPrazosDaRetificacao.Conferir(processo.CronogramaFases, processo.Etapas, andamento, origem.DeclaracaoConferida(processo).Origem);
        IReadOnlyList<FieldError> ciclos = ConferenciaDoCicloRecursalAberto.Conferir(
            daBase.Cronograma.CronogramaFases, daBase.Avaliacao.Etapas, processo.CronogramaFases, processo.Etapas, lidos.ItensPublicados);
        IReadOnlyList<FieldError> ciclosNovos = ConferirCiclosNovos(processo, origem, daBase, lidos);

        DeclaracoesDoDocumento? declaracoesDaBase = DeclaracoesDaBase(origem);
        MudancaNosMotivos? mudanca = ApurarMudancaNosMotivos(origem, processo, daBase, declaracoesDaBase);
        return new CondicoesConferidas([.. ConferirAlteracoesDoDocumento(origem, daBase, andamento), .. ConferirPublico(origem, andamento), .. ConferirComprovacao(origem, processo, daBase, andamento, declaracoesDaBase), .. (mudanca is null ? [] : ConferenciaDosMotivosDaRetificacao.Conferir(mudanca, andamento))], [.. prazos, .. ciclos, .. ConferenciaDosPrazosEmEncerramento.Conferir(processo.Formularios, processo.CronogramaFases, lidos)], ciclosNovos)
        {
            MotivosQueSaem = mudanca?.RetiradosAceitos(lidos.FasesIniciadas) ?? [],
            DeclaracoesAusentes = DeclaracoesAusentesEmFasesProtegidas.DaVersao(daBase.Cronograma, daBase.Avaliacao, andamento)
        };
    }

    private static MudancaNosMotivos? ApurarMudancaNosMotivos(RetificacaoPeloDocumento origem, ProcessoSeletivo processo,
        ConfiguracaoPublicada daBase, DeclaracoesDoDocumento? declaracoesDaBase) =>
        declaracoesDaBase is null || !origem.Documento.Alteracoes.MudamOsMotivos ? null : MudancaNosMotivos.Apurar(
            declaracoesDaBase.MotivosDeDecisao, origem.Documento.Declaracoes.MotivosDeDecisao, processo.Declaracao(), daBase);

    private static IReadOnlyList<FieldError> ConferirAlteracoesDoDocumento(
        RetificacaoPeloDocumento origem, ConfiguracaoPublicada daBase, AndamentoDasFases andamento) =>
    [
        .. AlteracoesAceitasNaRetificacao.Conferir(origem.Documento.Alteracoes, daBase.ManifestacaoDeInteresse),
        .. ConferenciaDosFormulariosDeFaseConcluida.Conferir(origem.Documento.Alteracoes, origem.Documento.Declaracoes.Formularios, andamento),
        .. ConferenciaDasBancasEmFaseIniciada.Conferir(origem.Documento.Alteracoes, andamento),
        .. ConferenciaDoProdutoJaPublicadoNaRetificacao.Conferir(origem.Documento.Alteracoes, andamento),
    ];

    private static IEnumerable<FieldError> ConferirPublico(RetificacaoPeloDocumento origem, AndamentoDasFases andamento)
    {
        foreach (AlteracoesDoDocumento.Alteracao alteracao in origem.Documento.Alteracoes.Itens.Where(AlteracoesAceitasNaRetificacao.CondicaoDoPublicoDaEtapa).DistinctBy(static item => item.Chave))
        {
            EtapaProcesso? etapa = andamento.EtapasDaBase.FirstOrDefault(e => e.Chave.Valor == alteracao.Chave);
            FaseCronograma? fase = andamento.FasesDaBase.FirstOrDefault(f => f.Codigo == etapa?.FaseCodigo);
            if (fase is null || andamento.Da(fase) == AndamentoDaFase.PorComecar) continue;
            string codigo = andamento.Da(fase) == AndamentoDaFase.Concluida ? RetificacaoErrorCodes.FaseConcluidaAlterada : RetificacaoErrorCodes.FaseEmAndamentoAlterada;
            yield return new FieldError(alteracao.Ponteiro, new DomainError(codigo, "A fase já começou, e a condição do público da etapa não muda."));
        }
    }

    private static IReadOnlyList<FieldError> ConferirCiclosNovos(ProcessoSeletivo processo, RetificacaoPeloDocumento origem,
        ConfiguracaoPublicada daBase, DadosDaExecucao lidos) => ConferenciaDoCicloNovoDaRetificacao.Conferir(
            daBase.Cronograma.CronogramaFases, daBase.Avaliacao.Etapas, processo.CronogramaFases, processo.Etapas,
            origem.CiclosNovos, lidos, NomesDaVersaoPublicada(origem));

    private DeclaracoesDoDocumento? DeclaracoesDaBase(RetificacaoPeloDocumento origem)
    {
        AlteracoesDoDocumento alteracoes = origem.Documento.Alteracoes;
        return alteracoes.MudamAsExigencias || alteracoes.MudamOsMotivos
            ? DeclaracoesDoDocumentoLidas.De(comparacao.Projetar(origem.Base.VersaoVigente)) : null;
    }

    private static IReadOnlyList<FieldError> ConferirComprovacao(RetificacaoPeloDocumento origem, ProcessoSeletivo processo,
        ConfiguracaoPublicada daBase, AndamentoDasFases andamento, DeclaracoesDoDocumento? declaracoesDaBase)
    {
        if (!origem.Documento.Alteracoes.MudamAsExigencias) return [];
        ExigenciasNoDocumento? baseNoDocumento = declaracoesDaBase!.Exigencias;
        ExigenciasNoDocumento? enviado = origem.Documento.Declaracoes.Exigencias;
        HashSet<string> adotadas = processo.Declaracao().Exigencias.DocumentosExigidos.Select(static e => e.Chave.Valor).ToHashSet(StringComparer.Ordinal);
        HashSet<string> recusadas = (enviado?.Exigencias ?? []).Where(e => !adotadas.Contains(e.Chave)).Select(static e => e.Chave).ToHashSet(StringComparer.Ordinal);
        return [.. ConferenciaDasExigenciasDeFaseConcluida.Conferir(origem.Documento.Alteracoes, enviado, daBase.Exigencias, andamento),
            .. ConferenciaDasRegrasDeComprovacaoDaRetificacao.Conferir(baseNoDocumento?.RegrasDeComprovacao ?? [],
                enviado?.RegrasDeComprovacao ?? [], origem.Documento.Alteracoes, recusadas, daBase.Exigencias, andamento)];
    }

    // Os nomes vêm das cópias que a versão publicada guarda dos tipos de ato, e não do catálogo vivo; a leitura delas já foi conferida antes.
    private static NomesDosTiposDeAto NomesDaVersaoPublicada(RetificacaoPeloDocumento origem) =>
        new(origem.TiposJaCongelados().Value!.ToDictionary(static tipo => tipo.Key, static tipo => tipo.Value.Nome, StringComparer.Ordinal));
}
