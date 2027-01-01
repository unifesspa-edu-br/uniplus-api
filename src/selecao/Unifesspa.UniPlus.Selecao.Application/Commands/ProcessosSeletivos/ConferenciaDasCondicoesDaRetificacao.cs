namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Domain.Entities;
using Domain.ProcessosSeletivos.Cronograma;
using Domain.ProcessosSeletivos.Etapas;
using Domain.ProcessosSeletivos.FasesEEtapas;
using Domain.ProcessosSeletivos.LeituraDoDocumento;
using Domain.ProcessosSeletivos.Retificacao;
using Domain.ProcessosSeletivos.Vagas;
using Domain.ValueObjects;

using Kernel.Results;

using Services;
using Services.DocumentoDaConfiguracao;
using Services.Portarias;
using Services.Retificacao;

/// <summary>
/// O que a retificação confere sobre o que o processo já fez e o documento mudou: as diferenças que a retificação ainda não aceita
/// (apontadas no documento enviado) e as recusas das regras de prazo e do ciclo recursal aberto (no caminho padrão da
/// configuração, que quem monta a resposta converte em ponteiro do documento enviado) e as do ciclo novo (sem campo ou no item
/// do pedido, que não são caminho do documento e por isso não se convertem).
/// </summary>
internal sealed record CondicoesConferidas(IReadOnlyList<FieldError> Alteracoes, IReadOnlyList<FieldError> Prazos, IReadOnlyList<FieldError> CiclosNovos)
{
    internal DeclaracoesMantidasAusentes DeclaracoesAusentes { get; init; } = DeclaracoesMantidasAusentes.Nenhuma();

    internal IReadOnlyList<MotivoComLugar> MotivosQueSaem { get; init; } = [];

    /// <summary>Avisos que não impedem o envio; cada um avisa que uma fase ficou sem assinantes.</summary>
    internal IReadOnlyList<AvisoConformidade> Avisos { get; init; } = [];

    /// <summary>Nada a conferir: a operação não é uma retificação.</summary>
    public static CondicoesConferidas Nenhuma { get; } = new([], [], []);
}

public sealed class ConferenciaDasCondicoesDaRetificacao(
    LeituraDosDadosDaExecucao dados, ComparacaoComAVersaoBase comparacao, PortariasNaRetificacao portarias)
{
    internal async Task<CondicoesConferidas> ConferirAsync(
        ProcessoSeletivo processo, RetificacaoPeloDocumento origem, InstanteDoComando instante, CancellationToken cancellationToken)
    {
        return origem.Base.VersaoReidratada.IsSuccess
            ? await ConferirContraAVersaoVigenteAsync(processo, origem, instante, cancellationToken).ConfigureAwait(false)
            : await ConferirSemVersaoReidratadaAsync(processo.Id, origem, instante, cancellationToken).ConfigureAwait(false);
    }

    private async Task<CondicoesConferidas> ConferirSemVersaoReidratadaAsync(
        Guid processoId, RetificacaoPeloDocumento origem, InstanteDoComando instante, CancellationToken cancellationToken)
    {
        (IReadOnlySet<Guid> registradas, IReadOnlySet<Guid> emMontagem) = await dados.LerDesignacoesAsync(
            origem.Documento.IdentificadoresDasBancasRetiradas, instante.Instante, cancellationToken).ConfigureAwait(false);
        AtosDasBancas atos = await dados.LerAtosAsync(processoId, origem.Documento.IdentificadoresDasBancasRetiradas, cancellationToken).ConfigureAwait(false);
        return new CondicoesConferidas([.. AlteracoesAceitasNaRetificacao.Conferir(origem.Documento.Alteracoes, null, null),
            .. ConferenciaDosVinculosDasBancasRetiradas.Conferir(origem.Documento.BancasQueDeixamDeAtuar, registradas, emMontagem, atos)], [], []);
    }

    private async Task<CondicoesConferidas> ConferirContraAVersaoVigenteAsync(
        ProcessoSeletivo processo, RetificacaoPeloDocumento origem, InstanteDoComando instante, CancellationToken cancellationToken)
    {
        ConfiguracaoPublicada daBase = origem.Base.VersaoReidratada.Value!.Configuracao;
        Guid[] retiradas = origem.Documento.IdentificadoresDasBancasRetiradas;
        DadosDaExecucao lidos = await dados.LerAsync(processo.Id, daBase, instante.Instante, retiradas, cancellationToken).ConfigureAwait(false);
        lidos = lidos with { PortariasComPessoasPorBanca = await portarias.ComPessoasPorBancaAsync(processo.Id, retiradas, cancellationToken).ConfigureAwait(false) };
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
        IReadOnlyList<AssinantesAntesEDepois> assinantes = AssinantesAntesEDepois.Das(
            origem.Documento.Alteracoes, origem.Documento.Declaracoes, daBase.Cronograma.CronogramaFases, processo.CronogramaFases);

        CondicoesConferidas condicoes = ConferirAlteracoes(processo, origem, daBase, andamento, lidos, (prazos, ciclos), ciclosNovos);
        return condicoes with { Avisos = AvisosDaFaseSemAssinantes.Das(assinantes, andamento) };
    }

    private CondicoesConferidas ConferirAlteracoes(ProcessoSeletivo processo, RetificacaoPeloDocumento origem,
        ConfiguracaoPublicada daBase, AndamentoDasFases andamento, DadosDaExecucao lidos,
        (IReadOnlyList<FieldError> Prazos, IReadOnlyList<FieldError> Ciclos) prazosECiclos, IReadOnlyList<FieldError> ciclosNovos)
    {
        DeclaracoesDoDocumento? declaracoesDaBase = DeclaracoesDaBase(origem);
        MudancaNosMotivos? mudanca = ApurarMudancaNosMotivos(origem, processo, daBase, declaracoesDaBase);
        IReadOnlyList<FieldError> alteracoesConferidas = [.. ConferirAlteracoesDoDocumento(origem, daBase, andamento, processo),
            .. ConferenciaDosVinculosDasBancasRetiradas.Conferir(origem.Documento.BancasQueDeixamDeAtuar, lidos,
                CronogramaDoProcesso.Do(daBase.Cronograma.CronogramaFases), EtapasDoProcesso.Das(daBase.Avaliacao.Etapas)),
            .. ConferirComprovacao(origem, processo, daBase, andamento, declaracoesDaBase),
            .. (mudanca is null ? [] : ConferenciaDosMotivosDaRetificacao.Conferir(mudanca, andamento))];
        IReadOnlyList<FieldError> prazosConferidos = [.. prazosECiclos.Prazos, .. prazosECiclos.Ciclos,
            .. ConferenciaDosPrazosEmEncerramento.Conferir(processo.Formularios, processo.CronogramaFases, lidos)];
        return new CondicoesConferidas(alteracoesConferidas, prazosConferidos, ciclosNovos)
        {
            MotivosQueSaem = mudanca?.RetiradosAceitos(lidos.FasesIniciadas) ?? [],
            DeclaracoesAusentes = DeclaracoesMantidasAusentes.DaVersao(daBase, andamento, origem.Documento.Alteracoes.MudaOPreenchimento)
        };
    }

    private static MudancaNosMotivos? ApurarMudancaNosMotivos(RetificacaoPeloDocumento origem, ProcessoSeletivo processo,
        ConfiguracaoPublicada daBase, DeclaracoesDoDocumento? declaracoesDaBase) =>
        declaracoesDaBase is null || !(origem.Documento.Alteracoes.MudamOsMotivos || origem.Documento.Alteracoes.HaLugaresRetirados) ? null : MudancaNosMotivos.Apurar(
            declaracoesDaBase.MotivosDeDecisao, origem.Documento.Declaracoes.MotivosDeDecisao, processo.Declaracao(), daBase, origem.Documento.Alteracoes);

    private static IReadOnlyList<FieldError> ConferirAlteracoesDoDocumento(
        RetificacaoPeloDocumento origem, ConfiguracaoPublicada daBase, AndamentoDasFases andamento, ProcessoSeletivo processo) =>
    [
        .. AlteracoesAceitasNaRetificacao.Conferir(origem.Documento.Alteracoes, daBase.ManifestacaoDeInteresse, daBase.Coleta.FormulariosDeclarados, SituacaoDoPreenchimento(daBase, andamento),
            daBase.Cronograma.CronogramaFases.Where(f => origem.Documento.Alteracoes.ChavesDasFasesRetiradas.Contains(f.Chave.Valor)).Select(static f => f.Id).ToHashSet()),
        .. ConferirRemanejamento(origem, daBase),
        .. ConferenciaDoCronogramaRetificado.Conferir(origem.Documento.Alteracoes, andamento, processo.CronogramaFases, processo.Etapas),
        .. ConferenciaDaMudancaDeFaseDaEtapa.Conferir(origem.Documento.Alteracoes, andamento, processo.Etapas),
        .. ConferenciaDasBancasEmFaseIniciada.ConferirPublico(origem.Documento.Alteracoes, andamento),
        .. ConferenciaDosFormulariosDeFaseConcluida.Conferir(origem.Documento.Alteracoes, origem.Documento.Declaracoes.Formularios, daBase.Coleta.FormulariosDeclarados, andamento),
        .. ConferenciaDasBancasEmFaseIniciada.Conferir(origem.Documento.Alteracoes, andamento, origem.Documento.BancasRetiradas),
        .. ConferenciaDoProdutoJaPublicadoNaRetificacao.Conferir(origem.Documento.Alteracoes, origem.Documento.Declaracoes, andamento),
        .. ConferenciaDosAssinantesDeItemExecutado.Conferir(origem.Documento.Alteracoes, andamento),
    ];

    private static SituacaoDoPreenchimentoPublicado SituacaoDoPreenchimento(ConfiguracaoPublicada daBase, AndamentoDasFases andamento) =>
        new(daBase.Vagas.Cascata is not null, daBase.Vagas.Preenchimento is not null, PublicacaoDoResultadoDaClassificacao.JaOcorreu(andamento));

    private static IReadOnlyList<FieldError> ConferirRemanejamento(RetificacaoPeloDocumento origem, ConfiguracaoPublicada daBase)
    {
        PreenchimentoNoDocumento? preenchimento = origem.Documento.Declaracoes.Vagas?.Preenchimento;
        return preenchimento is null ? [] : [.. ConferenciaDoRemanejamentoPublicado.Conferir(daBase.Vagas.Cascata,
            new PreenchimentoDeclarado(null, null, null, preenchimento.OrdemDeOcupacao, preenchimento.QuadroDeRemanejamento))
            .Select(erro => erro with { Field = PonteiroNoDocumento.Converter(erro.Field, OrigemNoDocumento.Identidade) })];
    }

    private static IReadOnlyList<FieldError> ConferirCiclosNovos(ProcessoSeletivo processo, RetificacaoPeloDocumento origem,
        ConfiguracaoPublicada daBase, DadosDaExecucao lidos) => ConferenciaDoCicloNovoDaRetificacao.Conferir(
            daBase.Cronograma.CronogramaFases, daBase.Avaliacao.Etapas, processo.CronogramaFases, processo.Etapas,
            origem.CiclosNovos, lidos, NomesDaVersaoPublicada(origem));

    private DeclaracoesDoDocumento? DeclaracoesDaBase(RetificacaoPeloDocumento origem)
    {
        AlteracoesDoDocumento alteracoes = origem.Documento.Alteracoes;
        return alteracoes.MudamAsExigencias || alteracoes.MudamOsMotivos || alteracoes.HaLugaresRetirados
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
