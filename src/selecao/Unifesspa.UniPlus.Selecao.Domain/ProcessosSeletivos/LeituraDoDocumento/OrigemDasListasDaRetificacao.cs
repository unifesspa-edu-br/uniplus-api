namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Classificacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// A posição enviada das partes que a retificação mantém e que a configuração entrega em ordem própria: os recursos e os
/// procedimentos, as modalidades convocadas por banca, as ofertas de vagas, as regras de eliminação, os dados da coleta e as condições
/// das exigências. A recusa de uma conferência aponta a parte onde o documento a escreveu.
/// </summary>
public static class OrigemDasListasDaRetificacao
{
    /// <summary>As posições das listas; as que <paramref name="dasInclusoes"/> já guarda não se repetem.</summary>
    public static OrigemNoDocumento Das(DeclaracoesDoDocumento documento, ConfiguracaoDeclarada configuracao, OrigemNoDocumento? dasInclusoes = null)
    {
        ArgumentNullException.ThrowIfNull(documento);
        ArgumentNullException.ThrowIfNull(configuracao);
        return ListasDasPartesNaRetificacao.Origem(PartesNoDocumentoEnviado.Achadas(
        [
            .. ListasDasPartesNaRetificacao.FasesDoDocumento(documento, configuracao).SelectMany(par => DaFase(par, configuracao.Cronograma.ConferenciasDasBancas)),
            .. ListasDasPartesNaRetificacao.EtapasDoDocumento(documento, configuracao).SelectMany(par => DaEtapa(par, configuracao.Avaliacao.ConferenciasDasBancas)),
            .. DasVagas(configuracao.Vagas.DistribuicaoVagas, documento.Vagas?.Distribuicoes ?? []),
            .. DasEliminacoes(configuracao.Avaliacao, documento),
            .. DaColeta(configuracao.Coleta, documento),
            .. DasExigencias(configuracao.Exigencias.DocumentosExigidos, documento.Exigencias?.Exigencias ?? []),
        ]), dasInclusoes);
    }

    private static IEnumerable<(string, IReadOnlyList<int>?)> DaFase(
        (string Lugar, FaseCronograma Fase, FaseNoDocumento Enviada) par, ConferenciasDasBancasPorChave conferencias) =>
    [
        ($"{par.Lugar}.{FaseDeclarada.ListaDosProcedimentosDeRecurso}",
            Procedimentos(par.Fase.RegraRecurso?.Procedimentos, par.Enviada.RegraDeRecurso?.Procedimentos, [])),
        .. par.Fase.BancasRequeridas.Select((banca, indice) => DaBanca(
            $"{par.Lugar}.{FaseDeclarada.ListaDasBancasRequeridas}[{indice}]", conferencias.Da(banca.Chave), par.Enviada.Bancas)),
    ];

    private static IEnumerable<(string, IReadOnlyList<int>?)> DaEtapa(
        (string Lugar, EtapaProcesso Etapa, EtapaNoDocumento Enviada) par, ConferenciasDasBancasPorChave conferencias) =>
    [
        .. DosRecursos($"{par.Lugar}.{EtapaDeclarada.ListaDosRecursos}", par.Etapa, par.Enviada.Recursos),
        .. par.Etapa.Bancas.Select((banca, indice) => DaBanca(
            $"{par.Lugar}.{EtapaDeclarada.ListaDasBancas}[{indice}]", conferencias.Da(banca.Chave), par.Enviada.Bancas)),
    ];

    private static (string, IReadOnlyList<int>?) DaBanca(
        string lugar, ConferenciaDaBancaDeclarada banca, IReadOnlyList<BancaNoDocumento> enviadas) =>
        ($"{lugar}.modalidadesDaConvocacao", PartesNoDocumentoEnviado.Posicoes(
            (banca.Modalidades ?? []).Select(static modalidade => modalidade.Codigo),
            enviadas.FirstOrDefault(enviada => enviada.Chave == banca.Chave.Valor)?.ModalidadesDaConvocacao ?? []));

    private static IEnumerable<(string, IReadOnlyList<int>?)> DosRecursos(string lista, EtapaProcesso etapa, IReadOnlyList<RecursoDaEtapaNoDocumento> enviados)
    {
        RecursoDaEtapa[] recursos = [.. etapa.Recursos];
        IReadOnlyList<int>? posicoes = PartesNoDocumentoEnviado.Posicoes(recursos, enviados, static enviado => enviado.PosicaoNoDocumento,
            (recurso, enviado) => MesmaRegra(recurso.Regra, enviado.Regra.Regra)
                && etapa.Produtos.Any(produto => produto.Id == recurso.ProdutoAncoraId && produto.AtoCodigo == enviado.Regra.AtoAncoraCodigo));
        return posicoes is null
            ? []
            : [(lista, posicoes), .. recursos.Select((recurso, indice) => (
                $"{lista}[{indice}].{EtapaDeclarada.ListaDosProcedimentosDoRecurso}",
                Procedimentos(recurso.Procedimentos, enviados.First(enviado => enviado.PosicaoNoDocumento == posicoes[indice]).Regra.Procedimentos, etapa.ItensDeAvaliacao)))];
    }

    private static IReadOnlyList<int>? Procedimentos(
        ProcedimentosDeRecurso? gravados, IReadOnlyList<ProcedimentoNoDocumento>? enviados, IEnumerable<ItemDeAvaliacao> itens) =>
        PartesNoDocumentoEnviado.Posicoes(gravados?.Itens ?? [], enviados ?? [], static enviado => enviado.PosicaoNoDocumento, (gravado, enviado) =>
            gravado.TipoDeDecisao == enviado.TipoDeDecisao && MesmaRegra(gravado.Regra, enviado.Regra) && gravado.Alvo == Alvo(enviado.Alvo, itens));

    private static AlvoDoProcedimentoDeRecurso? Alvo(AlvoNoDocumento? enviado, IEnumerable<ItemDeAvaliacao> itens) => enviado switch
    {
        { ItemChave: { } chave } => itens.FirstOrDefault(item => item.Chave.Valor == chave) is { } item ? AlvoDoProcedimentoDeRecurso.DoItem(item.Id) : null,
        { AreaDoEnem: { } area } => AlvoDoProcedimentoDeRecurso.DaArea(area),
        _ => null,
    };

    private static IEnumerable<(string, IReadOnlyList<int>?)> DasVagas(
        IReadOnlyList<ConfiguracaoDistribuicaoVagas> ofertas, IReadOnlyList<DistribuicaoNoDocumento> enviadas) =>
    [
        (LeituraDasDistribuicoesDeVagas.Lista, PartesNoDocumentoEnviado.Posicoes(ofertas, enviadas,
            static enviada => enviada.PosicaoNoDocumento, static (oferta, enviada) => oferta.OfertaCurso?.Codigo == enviada.OfertaCursoCodigo)),
        .. ofertas.Select((oferta, indice) => (LeituraDasDistribuicoesDeVagas.CaminhoDasModalidades(indice), PartesNoDocumentoEnviado.Posicoes(
            oferta.Modalidades, enviadas.FirstOrDefault(enviada => enviada.OfertaCursoCodigo == oferta.OfertaCurso?.Codigo)?.Modalidades ?? [],
            static enviada => enviada.PosicaoNoDocumento, static (modalidade, enviada) => modalidade.Codigo == enviada.Codigo))),
    ];

    private static IEnumerable<(string, IReadOnlyList<int>?)> DasEliminacoes(AvaliacaoDeclarada avaliacao, DeclaracoesDoDocumento documento) =>
    [
        (LeituraDasRegrasDeEliminacao.Lista, PartesNoDocumentoEnviado.Posicoes(
            avaliacao.Classificacao?.RegrasEliminacao ?? [], documento.Classificacao?.RegrasEliminacao ?? [], static enviada => enviada.PosicaoNoDocumento,
            (gravada, enviada) => MesmaRegra(gravada.Regra, enviada.Regra) && gravada.Parametros == Parametros(enviada, avaliacao.Etapas))),
    ];

    private static ParametrosRegraEliminacao? Parametros(RegraDeEliminacaoNoDocumento enviada, IReadOnlyList<EtapaProcesso> etapas) =>
        ParametrosDeclaradosDaEliminacao.Montar(enviada.Regra.Codigo ?? string.Empty, etapas.FirstOrDefault(etapa => etapa.Chave.Valor == enviada.EtapaChave)?.Id,
            enviada.NotaMinima, enviada.Minimo, enviada.AreaCodigo).Value;

    private static IEnumerable<(string, IReadOnlyList<int>?)> DaColeta(ColetaDeclarada coleta, DeclaracoesDoDocumento documento) =>
    [
        (PartesRecusadasDaColeta.ListaDosCalculos, PartesNoDocumentoEnviado.Posicoes(coleta.RegrasDerivacao, documento.CalculosDosDados,
            static enviado => enviado.PosicaoNoDocumento, static (calculo, enviado) => calculo.CodigoDado == enviado.CodigoDoDado)),
        (LeituraDasOpcoesDosDados.Lista, PartesNoDocumentoEnviado.Posicoes(coleta.OpcoesDosDados, documento.OpcoesDosDados,
            static enviado => enviado.PosicaoNoDocumento, static (opcoes, enviado) => opcoes.DadoCodigo == enviado.DadoCodigo)),
    ];

    private static IEnumerable<(string, IReadOnlyList<int>?)> DasExigencias(IReadOnlyList<DocumentoExigido> exigencias, IReadOnlyList<ExigenciaNoDocumento> enviadas) =>
        exigencias.SelectMany((exigencia, indice) => enviadas.FirstOrDefault(enviada => enviada.Chave == exigencia.Chave.Valor) is { } enviada
            ? DaExigencia($"{PartesRecusadasDasExigencias.ListaDasExigencias}[{indice}]", exigencia, enviada) : []);

    private static IEnumerable<(string, IReadOnlyList<int>?)> DaExigencia(string lugar, DocumentoExigido exigencia, ExigenciaNoDocumento enviada) =>
    [
        ($"{lugar}.dadosComprovados", PartesNoDocumentoEnviado.Posicoes(exigencia.DadosComprovados, enviada.DadosComprovados)),
        .. CondicoesNoDocumentoEnviado.Listas($"{lugar}.{LeituraDasCondicoesDaExigencia.CampoDasCondicoes}",
            [.. exigencia.Condicoes.GroupBy(static condicao => condicao.Clausula).OrderBy(static clausula => clausula.Key)
                .Select(static clausula => (IReadOnlyList<CondicoesNoDocumentoEnviado.Comparacao>)
                    [.. clausula.Select(static condicao => CondicoesNoDocumentoEnviado.Da(condicao.Dado, condicao.Operador, condicao.Valor))])],
            enviada.Condicoes),
    ];

    private static bool MesmaRegra(ReferenciaRegra gravada, ReferenciaDeRegraNoDocumento enviada) =>
        gravada.Codigo == enviada.Codigo && gravada.Versao == enviada.Versao;
}
