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
        AndamentoDasFases andamento = new(daBase.Cronograma.CronogramaFases, daBase.Avaliacao.Etapas, lidos);

        IReadOnlyList<FieldError> prazos = ConferenciaDosPrazosDaRetificacao.Conferir(processo.CronogramaFases, processo.Etapas, andamento, origem.DeclaracaoConferida(processo).Origem);
        IReadOnlyList<FieldError> ciclos = ConferenciaDoCicloRecursalAberto.Conferir(
            daBase.Cronograma.CronogramaFases, daBase.Avaliacao.Etapas, processo.CronogramaFases, processo.Etapas, lidos.ItensPublicados);
        IReadOnlyList<FieldError> ciclosNovos = ConferirCiclosNovos(processo, origem, daBase, lidos);

        DeclaracoesDoDocumento? declaracoesDaBase = DeclaracoesDaBase(origem);
        return new CondicoesConferidas([.. AlteracoesAceitasNaRetificacao.Conferir(origem.Documento.Alteracoes, daBase.ManifestacaoDeInteresse), .. ConferirComprovacao(origem, processo, daBase, andamento, declaracoesDaBase), .. ConferirMotivos(origem, declaracoesDaBase, processo, daBase, andamento)], [.. prazos, .. ciclos, .. ConferenciaDosPrazosEmEncerramento.Conferir(processo.Formularios, processo.CronogramaFases, lidos)], ciclosNovos);
    }

    private static IReadOnlyList<FieldError> ConferirCiclosNovos(ProcessoSeletivo processo, RetificacaoPeloDocumento origem,
        ConfiguracaoPublicada daBase, DadosDaExecucao lidos) => ConferenciaDoCicloNovoDaRetificacao.Conferir(
            daBase.Cronograma.CronogramaFases, daBase.Avaliacao.Etapas, processo.CronogramaFases, processo.Etapas,
            origem.CiclosNovos, lidos, NomesDaVersaoPublicada(origem));

    private DeclaracoesDoDocumento? DeclaracoesDaBase(RetificacaoPeloDocumento origem)
    {
        AlteracoesDoDocumento alteracoes = origem.Documento.Alteracoes;
        return alteracoes.MudamAsExigencias || alteracoes.Itens.Any(static item => item.Bloco == "/motivosDeDecisao")
            ? DeclaracoesDoDocumentoLidas.De(comparacao.Projetar(origem.Base.VersaoVigente)) : null;
    }

    private static IReadOnlyList<FieldError> ConferirMotivos(RetificacaoPeloDocumento origem, DeclaracoesDoDocumento? daBase, ProcessoSeletivo processo, ConfiguracaoPublicada basePublicada, AndamentoDasFases andamento) =>
        daBase is null || !origem.Documento.Alteracoes.Itens.Any(static item => item.Bloco == "/motivosDeDecisao")
            ? [] : ConferenciaDosMotivosDaRetificacao.Conferir(MudancaNosMotivos.Apurar(daBase.MotivosDeDecisao, origem.Documento.Declaracoes.MotivosDeDecisao, processo.Declaracao(), basePublicada), andamento);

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
