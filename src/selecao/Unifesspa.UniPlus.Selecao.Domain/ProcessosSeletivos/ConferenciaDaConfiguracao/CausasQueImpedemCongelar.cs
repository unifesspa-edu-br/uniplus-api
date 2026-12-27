namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ConferenciaDaConfiguracao;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Assinantes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cascata;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ConceitoDaAvaliacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ConsequenciasDoDescumprimento;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Edicao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Exigencias;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.HomologacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ImportacaoDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Prazos;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ProvaPresencial;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Todas as causas que impedem congelar a configuração, na ordem única dos assuntos de regra e, dentro de cada um, na posição
/// de entrada (ADR-0125). Cada assunto devolve todas as suas causas: só deixa de avaliar a regra que lê o dado que outra
/// recusou, e isso vive dentro da regra que o lê. As regras falam o nome do corpo do pedido, e a conversão do campo no ponteiro do
/// documento da configuração (<see cref="PonteiroNoDocumento"/>) é de quem entrega as causas ao cliente. O assunto das
/// declarações traz também as partes que a leitura recusou (<see cref="OrigemNoDocumento.PartesRecusadas"/>), na ordem em que o
/// documento as traz.
/// </summary>
internal static class CausasQueImpedemCongelar
{
    /// <summary>Os assuntos de regra na ordem única da conferência: cada um devolve todas as suas causas.</summary>
    internal static IReadOnlyList<AssuntoDaConferencia> Assuntos { get; } =
    [
        new(NomeDoAssunto.Identificacao, static c => Identificacao(c.Configuracao, c.Cadastros.ContagemDePrazos)),
        new(NomeDoAssunto.Conformidade, static c => ChecklistDeConformidade.CausasDeConformidade(c.Configuracao)),
        new(NomeDoAssunto.Declaracoes, static c => [.. DeclaracoesObrigatoriasDasBancas.Conferir(c.DecisoesDasBancas), .. Declaracoes(c.Configuracao.Origem, c.Cronograma, c.Etapas, c.DeclaracoesAusentes, c.Configuracao.Avaliacao.Etapas), .. CondicoesImpossiveis(c)]),
        new(NomeDoAssunto.ReferenciasDeRegra, static c => [.. ConferenciaDasReferenciasDeRegra.Conferir(c.Configuracao, c.Cadastros), .. DadosDoPublicoInexistentes(c), .. DadosDoPublicoSemDescritor(c)]),
        new(NomeDoAssunto.Conjunto, static c => Conjunto(c.Configuracao, c.Cronograma, c.Etapas, c.Cadastros.Precedencias)),
        new(NomeDoAssunto.Completude, static c => Completude(c.Configuracao, c.Cronograma, c.Etapas, c.Cadastros.ContagemDePrazos, c.Cadastros.TiposDeAtoUnicos.Nomes)),
        new(NomeDoAssunto.Recursos, static c => Recursos(c.Configuracao, c.Cronograma)),
        new(NomeDoAssunto.Bancas, static c => Bancas(c)),
        new(NomeDoAssunto.CorrecaoIndependente, static c => CorrecaoIndependente(c.Configuracao, c.Cadastros.Corretores)),
        new(NomeDoAssunto.TiposDeAto, static c => TiposDeAto(c.Cronograma, c.Etapas, c.Cadastros.TiposDeAtoUnicos)),
        new(NomeDoAssunto.PreenchimentoDasVagas, static c => CausasDoPreenchimentoDasVagas.Causas(c.Configuracao, c.Cadastros, c.DeclaracoesAusentes, c.MomentoEnviado)),
        new(NomeDoAssunto.ConsequenciasDoDescumprimento, static c => CoerenciaDaConsequenciaDoDescumprimento.Causas(c.Configuracao, c.Cadastros.DadosDeModalidade, c.Cronograma, c.Etapas)),
        new(NomeDoAssunto.CondicoesParaRegistrarConfiguracao, static c => CondicoesParaRegistrarConfiguracao.Causas(c.Configuracao, c.Cadastros)),
        new(NomeDoAssunto.MotivosDeDecisao, static c => MotivosDasDecisoes(c.Configuracao, c.Cadastros.MotivosEscolhidos, c.DeclaracoesAusentes)),
        new(NomeDoAssunto.ProvaPresencial, static c =>
        [
            .. ConferenciaDaProvaPresencial.Conferir(c.Configuracao.ProvaPresencial, c.Cadastros.MunicipiosDoGeo, c.Cadastros.LimiteDeMunicipiosDeProva),
            .. CidadeDeProvaNosFormularios.Conferir(c.Configuracao),
        ]),
        new(NomeDoAssunto.ImportacaoDoResultado, static c => ConferenciaDaImportacaoDoResultado.Julgar(c.Configuracao).Causas),
        new(NomeDoAssunto.Assinantes, static c => ConferenciaDosAssinantesDasFases.Conferir(c.Configuracao.Cronograma.CronogramaFases, c.Cadastros.Assinantes)),
    ];

    internal static IReadOnlyList<FieldError> De(ConfiguracaoDeclarada configuracao, CadastrosDaConfiguracao cadastros, DeclaracoesMantidasAusentes? ausentes = null, PresencaDaRegraDoMomento? momentoEnviado = null) =>
        De(ContextoDaConferencia.De(configuracao, cadastros, ausentes, momentoEnviado));

    internal static IReadOnlyList<FieldError> De(ContextoDaConferencia contexto) =>
        [.. Assuntos.SelectMany(assunto => CausasAoCongelar(assunto, contexto))];

    private static IEnumerable<FieldError> CausasAoCongelar(AssuntoDaConferencia assunto, ContextoDaConferencia contexto) =>
    [
        .. assunto.Causas(contexto),
        .. assunto.Nome switch
        {
            NomeDoAssunto.Declaracoes => ConferenciaDasOpcoesAoCongelar.Declaracoes(contexto),
            NomeDoAssunto.Conjunto => ConferenciaDasOpcoesAoCongelar.Conjunto(contexto),
            NomeDoAssunto.Completude => ConferenciaDasOpcoesAoCongelar.Completude(contexto),
            _ => [],
        },
    ];

    private static IEnumerable<FieldError> Identificacao(ConfiguracaoDeclarada configuracao, ContextoDeContagemDePrazos contexto) =>
    [
        .. RegrasDaCriacao.Recusas(configuracao),
        .. CausasDaRecusa.Da(ContagemDePrazos.PendenciaDoAlgoritmoDeContagem(configuracao), IdentidadeDoProcessoDeclarada.CampoDaConvencaoDeContagem),
        .. CausasDaRecusa.Da(ContagemDePrazos.PendenciaDoCalendarioVigente(configuracao, contexto), "identificacao"),
    ];

    // A parte que a leitura recusou já traz a causa como ponteiro do documento; vem na frente das recusas das declarações que ficaram.
    internal static IEnumerable<FieldError> Declaracoes(OrigemNoDocumento origem, CronogramaDoProcesso cronograma, EtapasDoProcesso etapas, DeclaracoesMantidasAusentes? ausentes = null, IReadOnlyList<EtapaProcesso>? etapasOriginais = null) =>
    [
        .. origem.PartesRecusadas.Select(static parte => parte.Causa),
        .. cronograma.RecusasDasDeclaracoes(),
        .. CondicoesObrigatorias(etapas, ausentes, etapasOriginais),
        .. etapas.Etapas.SelectMany((etapa, posicao) => CondicaoDoPublicoDaEtapa.Recusas(etapa.CondicaoDoPublico, $"etapas[{posicao}].condicaoDoPublico")),
        .. etapas.RecusasDasDeclaracoes(),
    ];

    private static IEnumerable<FieldError> CondicoesObrigatorias(EtapasDoProcesso etapas, DeclaracoesMantidasAusentes? ausentes, IReadOnlyList<EtapaProcesso>? etapasOriginais) =>
        etapas.Etapas.Select((etapa, posicao) => (etapa, posicao))
            .Where(par => par.etapa.CondicaoDoPublico is null && !par.etapa.ParteRecusadaEm("condicaoDoPublico") && (etapasOriginais is null || ausentes?.CondicaoDaEtapa(etapasOriginais[par.posicao].Chave) != true))
            .Select(static par => new FieldError($"etapas[{par.posicao}].condicaoDoPublico", CondicaoDoPublicoDaEtapa.Obrigatoria()));

    private static IEnumerable<FieldError> CondicoesImpossiveis(ContextoDaConferencia contexto)
    {
        return contexto.Etapas.Etapas.Select((etapa, posicao) => (etapa, posicao))
            .Where(par => contexto.PublicosDasEtapas[par.posicao] is { Count: 0 })
            .Select(par => new FieldError($"etapas[{par.posicao}].condicaoDoPublico", CondicaoDoPublicoDaEtapa.Impossivel()));
    }

    private static IEnumerable<FieldError> DadosDoPublicoInexistentes(ContextoDaConferencia contexto) =>
        contexto.Etapas.Etapas.SelectMany((etapa, indice) => etapa.CondicaoDoPublico?.NasPosicoes
            .Where(posicao => !contexto.Cadastros.DadosDoCandidato.ContainsKey(posicao.Condicao.Dado))
            .Select(posicao => new FieldError($"etapas[{indice}].condicaoDoPublico[{posicao.Clausula}][{posicao.Posicao}].codigoDoDado",
                CondicoesDoDocumento.DadoInexistente())) ?? []);

    private static IEnumerable<FieldError> DadosDoPublicoSemDescritor(ContextoDaConferencia contexto) =>
        contexto.Etapas.Etapas.SelectMany((etapa, indice) => etapa.CondicaoDoPublico?.NasPosicoes
            .Where(posicao => contexto.Cadastros.DadosDoCandidato.TryGetValue(posicao.Condicao.Dado, out DadoDoCandidatoCitado? citado)
                && PublicoDeModalidadesDaEtapa.Descritor(citado.Dado) is null)
            .Select(posicao => new FieldError($"etapas[{indice}].condicaoDoPublico[{posicao.Clausula}][{posicao.Posicao}].valor",
                new DomainError(PredicadoDnfErrorCodes.ValorIncompativelComTipo, "O tipo do dado não admite condição de público."))) ?? []);

    // A precedência do cadastro só é julgada quando a operação a leu: a conferência da publicação a repete porque o cadastro muda entre gravar e publicar.
    internal static IEnumerable<FieldError> Conjunto(ConfiguracaoDeclarada configuracao, CronogramaDoProcesso cronograma, EtapasDoProcesso etapas, PrecedenciasDosCadastros precedencias) =>
        Conjunto(configuracao, cronograma, etapas, precedencias, cronograma.ConferirEstrutura(), CausasDasPublicacoesPrevistas(configuracao));

    private static IEnumerable<FieldError> CausasDasPublicacoesPrevistas(ConfiguracaoDeclarada configuracao) =>
    [
        .. BancaDaPublicacaoPrevista.Conferir(configuracao),
        .. ConferenciaDoResultadoPorBanca.Conferir(configuracao),
    ];

    internal static IEnumerable<FieldError> ConjuntoDoCadastro(ConfiguracaoDeclarada configuracao, CronogramaDoProcesso cronograma, EtapasDoProcesso etapas, PrecedenciasDosCadastros precedencias) =>
        Conjunto(configuracao, cronograma, etapas, precedencias, cronograma.ConferirEstruturaDasFasesDeclaradas(), []);

    internal static IReadOnlyList<FieldError> IndependentesDaLeitura(ConfiguracaoDeclarada configuracao, DeclaracoesMantidasAusentes? ausentes, PresencaDaRegraDoMomento? momentoEnviado)
    {
        CronogramaDoProcesso cronograma = CronogramaDoProcesso.Do(configuracao.Cronograma.CronogramaFases, configuracao.Origem);
        EtapasDoProcesso etapas = EtapasDoProcesso.Das(configuracao.Avaliacao.Etapas, configuracao.Origem);
        return [.. DeclaracoesObrigatoriasDasBancas.Conferir(configuracao, ausentes),
            .. configuracao.Origem.PartesRecusadas.Where(IndependeDaLeitura).Select(static parte => parte.Causa),
            .. CondicoesObrigatorias(etapas, ausentes, configuracao.Avaliacao.Etapas),
            .. etapas.RecusasDasDeclaracoes().Where(static causa => causa.Error.Code == BancaErrorCodes.PapelIncompativelComEtapaDeConferencia),
            .. Conjunto(configuracao, cronograma, etapas, PrecedenciasDosCadastros.NaoLidas),
            .. ConferenciaDasBancas.ConferirMinimoDeBancasPorTipo(cronograma, etapas, configuracao.Cronograma.ConferenciasDasBancas, configuracao.Avaliacao.ConferenciasDasBancas),
            .. CausasDoPreenchimentoDasVagas.CausasDoMomento(configuracao, ausentes, momentoEnviado),
            .. ConferenciaDosAssinantesDasFases.Conferir(configuracao.Cronograma.CronogramaFases, CadastroDosAssinantes.NaoLido)];
    }

    private static bool IndependeDaLeitura(ParteRecusada parte) =>
        parte.Caminho.EndsWith(".condicaoDoPublico", StringComparison.Ordinal)
        || parte.Caminho.EndsWith("." + LeituraDaUnidadeResponsavel.CampoDaEtapa, StringComparison.Ordinal);

    private static IEnumerable<FieldError> Conjunto(ConfiguracaoDeclarada configuracao, CronogramaDoProcesso cronograma, EtapasDoProcesso etapas,
        PrecedenciasDosCadastros precedencias, IReadOnlyList<FieldError> estruturaDoCronograma, IEnumerable<FieldError> causasDasBancas) =>
    [
        .. AntesDaPrecedencia(configuracao, estruturaDoCronograma, causasDasBancas),
        .. precedencias.FoiLida ? cronograma.ConferirPrecedencia(precedencias.Arestas) : [],
        .. DepoisDaPrecedencia(cronograma, etapas),
    ];

    private static IEnumerable<FieldError> AntesDaPrecedencia(ConfiguracaoDeclarada configuracao,
        IReadOnlyList<FieldError> estruturaDoCronograma, IEnumerable<FieldError> causasDasBancas) =>
    [
        .. DatasDeReferenciaNoCronograma.ConferirConjunto(configuracao.Cronograma.CronogramaFases, configuracao.Exigencias.DocumentosExigidos, CaminhosDasExigencias.NaLista("exigencias", configuracao.Exigencias.DocumentosExigidos.Count)),
        .. ValidadorVinculoDaExigencia.RecusasDosVinculos(configuracao.Exigencias.DocumentosExigidos, CaminhosDasExigencias.NaLista("exigencias", configuracao.Exigencias.DocumentosExigidos.Count), configuracao.Cronograma.CronogramaFases, configuracao.Avaliacao.Etapas),
        .. estruturaDoCronograma,
        .. ConferenciaDosVinculosDePreAnalise.Conferir(configuracao),
        .. causasDasBancas,
    ];

    private static IEnumerable<FieldError> DepoisDaPrecedencia(CronogramaDoProcesso cronograma, EtapasDoProcesso etapas) =>
    [
        .. etapas.Conferir(),
        .. EtapasNoCronograma.ConferirFaseDasEtapas(cronograma, etapas),
        .. EtapasNoCronograma.ConferirJanelaDasEtapas(cronograma, etapas),
    ];

    private static IEnumerable<FieldError> Completude(
        ConfiguracaoDeclarada configuracao, CronogramaDoProcesso cronograma, EtapasDoProcesso etapas, ContextoDeContagemDePrazos contexto,
        NomesDosTiposDeAto nomes) =>
    [
        .. DatasDeReferenciaNoCronograma.ConferirCompletude(configuracao.Cronograma.CronogramaFases, configuracao.Exigencias.DocumentosExigidos, CaminhosDasExigencias.NaLista("exigencias", configuracao.Exigencias.DocumentosExigidos.Count)),
        .. EtapasNoCronograma.ConferirFasesQueAgrupamEtapas(cronograma, etapas),
        .. etapas.ConferirCompletude(),
        .. cronograma.ConferirCronogramaExigidoPeloProcesso(configuracao.Identidade.OrigemCandidatos, configuracao.Vagas.HaVagasOfertadas),
        .. ExigenciaDaHomologacaoPorOrigem.Causas(configuracao.Identidade.OrigemCandidatos, cronograma, etapas),
        .. EdicoesDoExameDaHomologacao.Causas(cronograma, configuracao.Coleta.OpcoesDeclaradas),
        .. PrecedenciaDaImportacaoDoInep.Conferir(cronograma, etapas, configuracao.Coleta.OpcoesDeclaradas).Causas,
        .. cronograma.ConferirCompletude(contexto.FusoInstitucional),
        .. CicloRecursalDoProcesso.Conferir(cronograma, etapas, nomes),
    ];

    private static IEnumerable<FieldError> Recursos(ConfiguracaoDeclarada configuracao, CronogramaDoProcesso cronograma) =>
    [
        .. PendenciasDosProcedimentosDeRecurso.CausasDosProcedimentosDeRecurso(configuracao),
        .. FormulariosDosRecursos.Causas(configuracao, cronograma),
        .. EfeitoSuspensivoAindaNaoAceito.Causas(configuracao),
    ];

    // Os candidatos atendidos são recusa da declaração da banca e já saem junto das declarações.
    private static IEnumerable<FieldError> Bancas(ContextoDaConferencia contexto) =>
    [
        .. QuemJulgaORecurso.SemBanca(contexto.Cronograma, contexto.Etapas),
        .. QuemJulgaORecurso.InstanciaSuperiorNaoAdmitida(contexto.Cronograma, contexto.Etapas),
        .. ConferenciaDaSegundaInstancia.Conferir(contexto.Cronograma, contexto.Etapas),
        .. ConferenciaDasBancas.ConferirMinimoDeBancasPorTipo(contexto.Cronograma, contexto.Etapas, contexto.Configuracao.Cronograma.ConferenciasDasBancas, contexto.Configuracao.Avaliacao.ConferenciasDasBancas),
        .. ExigenciaDasBancasDaHomologacao.BancaDeHomologacaoDasInscricoes(contexto.Configuracao.Identidade.OrigemCandidatos, contexto.Cronograma, contexto.Etapas).Causas,
        .. BancaDaConsultaDoInep.Conferir(contexto.Cronograma, contexto.Etapas).Causas,
        .. ExigenciaDasBancasDaHomologacao.BancaDeImportacaoDeCandidatos(contexto.Configuracao.Identidade.OrigemCandidatos, contexto.Cronograma, contexto.Etapas).Causas,
        .. ConferenciaDasBancas.ConferirRegrasDeDeliberacao(contexto.Cronograma, contexto.Etapas),
        .. ConferenciaDasDeclaracoesDoRecurso.Conferir(contexto.Cronograma, contexto.Etapas, contexto.Configuracao.Cronograma.ConferenciasDasBancas, contexto.Configuracao.Avaliacao.ConferenciasDasBancas),
        .. ConferenciaDasBancas.ConferirMinimoDeIntegrantes(contexto.Cronograma, contexto.Etapas, contexto.Cadastros.Corretores),
        .. ConferenciaDasCompetenciasDasBancas.ConferirComPublicos(contexto.Cronograma, contexto.Etapas, contexto.Configuracao.Cronograma.ConferenciasDasBancas,
            contexto.Configuracao.Avaliacao.ConferenciasDasBancas, contexto.Configuracao.Vagas.ModalidadesOferecidas,
            contexto.PublicosDasEtapas),
    ];

    private static IEnumerable<FieldError> CorrecaoIndependente(ConfiguracaoDeclarada configuracao, CorretoresDasEtapas corretores) =>
        CausasDaRecusa.NoCampo(PendenciasDaCorrecaoIndependente.CausasDaCorrecaoIndependente(configuracao, corretores), "etapas");

    // A repetição que é só a vaga já ocupada pelo ato da operação está no ato pedido, não no documento, e fica sem campo.
    private static IEnumerable<FieldError> TiposDeAto(CronogramaDoProcesso cronograma, EtapasDoProcesso etapas, TiposDeAtoUnicosPorObjeto tipos) =>
    [
        .. ConferenciaDosTiposDeAto.ConferirTiposSemVersaoVigente(cronograma, etapas, tipos),
        .. ConferenciaDosTiposDeAto.ConferirTiposUnicosRepetidos(cronograma, etapas, tipos),
        .. ConferenciaDosTiposDeAto.ConferirResultadosSemPapel(cronograma, etapas, tipos),
        .. ConferenciaDosTiposDeAto.ConferirTiposQueCongelamComoResultado(cronograma, etapas, tipos),
    ];

    // O motivo recusado por estar desativado ou por ter o tipo não declarado não conta para a cobertura. A avaliação que já
    // começou é considerada somente para as exigências de cobertura e declaração.
    private static IEnumerable<FieldError> MotivosDasDecisoes(ConfiguracaoDeclarada configuracao, MotivosEscolhidos motivos, DeclaracoesMantidasAusentes ausentes)
    {
        LugaresDaDecisao lugares = LugaresDaDecisao.Da(configuracao).ComAvaliacoesIniciadas(ausentes);

        return
        [
            .. motivos.Desativados(lugares),
            .. motivos.DeTipoNaoDeclarado(lugares),
            .. CoberturaDosMotivos.Faltas(configuracao, lugares, motivos.QueCompoemAVersao(lugares)),
        ];
    }
}
