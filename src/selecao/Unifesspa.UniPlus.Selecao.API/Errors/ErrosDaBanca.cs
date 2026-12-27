namespace Unifesspa.UniPlus.Selecao.API.Errors;

using Microsoft.AspNetCore.Http;

using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;

/// <summary>
/// Recusas da identificação, da composição e da regra de deliberação das bancas, e da banca que o recurso exige.
/// </summary>
internal static class ErrosDaBanca
{
    internal static IEnumerable<KeyValuePair<string, DomainErrorMapping>> Mapeamentos() =>
        [.. DaIdentificacaoDaBanca(), .. DaFaixaDeIntegrantes(), .. DaCompetenciaPorModalidade(), .. DaDistribuicaoDosCadastros(), .. DaDeclaracaoDaRegra(), .. DaExigenciaNaPublicacao(), .. DasDeclaracoesDoRecurso()];

    private static IEnumerable<KeyValuePair<string, DomainErrorMapping>> DasDeclaracoesDoRecurso() =>
    [
        new(BancaErrorCodes.VotacaoNaoSeAplica, new(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.banca.votacao_nao_se_aplica", "A votação não se aplica à banca dedicada em ato individual")),
        new(BancaErrorCodes.FormaDeAtribuicaoObrigatoria, new(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.banca.forma_de_atribuicao_obrigatoria", "A banca precisa informar a forma de atribuição do recurso")),
        new(BancaErrorCodes.BancaQueJulgaORecursoNaoSeAplica, new(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.banca.banca_que_julga_o_recurso_nao_se_aplica", "A declaração da banca que julga o recurso não se aplica")),
        new(BancaErrorCodes.BancaQueJulgaORecursoDivergente, new(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.banca.banca_que_julga_o_recurso_divergente", "As bancas declaram julgamentos diferentes")),
        new(BancaErrorCodes.CriteriosDeAtribuicaoDoRecursoDiferentes, new(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.banca.criterios_de_atribuicao_do_recurso_diferentes", "As bancas declaram critérios de atribuição diferentes")),
        new(BancaErrorCodes.QuemAvaliouComImpedimento, new(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.banca.quem_avaliou_com_impedimento", "O critério de atribuição contraria o impedimento")),
        new(BancaErrorCodes.QuemAvaliouComOutraBanca, new(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.banca.quem_avaliou_com_outra_banca", "O critério de atribuição contraria a banca julgadora")),
        new(BancaErrorCodes.CriterioDeAtribuicaoDoRecursoNaoSeAplica, new(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.banca.criterio_de_atribuicao_do_recurso_nao_se_aplica", "O critério não se aplica à banca que não julga recurso, julga por votação ou somente em 2ª instância")),
        new(BancaErrorCodes.RedesignacaoDeRecursoNaoSeAplica, new(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.banca.redesignacao_de_recurso_nao_se_aplica", "A redesignação não se aplica à banca que não julga recurso, julga por votação ou somente em 2ª instância")),
        new(BancaErrorCodes.QuemAvaliouSemDecisaoDeUmaPessoa, new(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.banca.quem_avaliou_sem_decisao_de_uma_pessoa", "A decisão contestada não foi tomada por uma pessoa")),
    ];

    private static IEnumerable<KeyValuePair<string, DomainErrorMapping>> DaIdentificacaoDaBanca() =>
    [
        new(BancaErrorCodes.PapelIncompativelComEtapaDeConferencia, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.banca.papel_incompativel_com_etapa_de_conferencia", "O tipo de banca não pode ficar na etapa de conferência")),
        new(BancaErrorCodes.FormaDaSessaoIncoerente, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.banca.forma_da_sessao_incoerente", "O local ou endereço da sessão não corresponde à forma escolhida")),
        new(BancaErrorCodes.LiberacaoDaDeclaracaoIncoerente, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.banca.liberacao_da_declaracao_incoerente", "Não foi possível definir quando liberar a declaração")),
        new(BancaErrorCodes.ConsequenciaDaAusenciaInvalida, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.banca.consequencia_da_ausencia_invalida", "A consequência da ausência não é uma opção conhecida")),
        new(BancaErrorCodes.ConsequenciaDaAusenciaSoEmBancaQueAvaliaOMerito, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.banca.consequencia_da_ausencia_so_em_banca_que_avalia_o_merito", "A consequência da ausência que muda o resultado exige banca que avalia o mérito")),
        new("publicacao_prevista.banca_fora_do_contexto", new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.publicacao_prevista.banca_fora_do_contexto", "A banca não pode publicar este resultado")),
        new(BancaErrorCodes.IdDuplicado, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.banca.id_duplicado", "Duas bancas da mesma fase ou etapa têm o mesmo identificador")),
    ];

    private static IEnumerable<KeyValuePair<string, DomainErrorMapping>> DaFaixaDeIntegrantes() =>
    [
        new(BancaErrorCodes.FaixaDeIntegrantesInvalida, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.banca.faixa_de_integrantes_invalida", "Faixa de integrantes inválida")),
        new(BancaErrorCodes.IntegrantesExatosComFaixa, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.banca.integrantes_exatos_com_faixa", "A quantidade de integrantes foi informada de duas maneiras")),
        new(BancaErrorCodes.FaixaExigeAtoIndividualSemVotacao, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.banca.faixa_exige_ato_individual_sem_votacao", "A banca não admite faixa de integrantes")),
    ];

    private static IEnumerable<KeyValuePair<string, DomainErrorMapping>> DaCompetenciaPorModalidade() =>
    [
        new(BancaErrorCodes.ModalidadeDaConvocacaoObrigatoria, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.banca.modalidade_da_convocacao_obrigatoria", "A banca precisa declarar ao menos uma modalidade da convocação que atende")),
        new(BancaErrorCodes.ModalidadeDaConvocacaoDesconhecida, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.banca.modalidade_da_convocacao_desconhecida", "Modalidade da convocação desconhecida")),
        new(BancaErrorCodes.ModalidadeDaConvocacaoRepetida, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.banca.modalidade_da_convocacao_repetida", "Modalidade da convocação repetida")),
        new(BancaErrorCodes.CompetenciasSobrepostas, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.banca.competencias_sobrepostas", "Duas bancas atendem a mesma modalidade")),
        new(BancaErrorCodes.ModalidadeForaDoPublico, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.banca.modalidade_fora_do_publico", "Modalidade fora do público")),
        new(BancaErrorCodes.ModalidadeSemAtendimento, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.banca.modalidade_sem_atendimento", "Modalidade sem banca responsável")),
    ];

    private static IEnumerable<KeyValuePair<string, DomainErrorMapping>> DaDistribuicaoDosCadastros() =>
    [
        new(BancaErrorCodes.LimiteDeCadastrosInvalido, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.banca.limite_de_cadastros_invalido", "Limite de cadastros inválido")),
        new(BancaErrorCodes.FormaDeAtribuicaoInvalida, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.banca.forma_de_atribuicao_invalida", "A forma de distribuir os cadastros não é reconhecida")),
        new(BancaErrorCodes.NaoPermiteAssumir, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.banca.nao_permite_assumir", "A banca não permite assumir cadastros")),
        new(BancaErrorCodes.CriterioDeAtribuicaoDoRecursoInvalido, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.banca.criterio_de_atribuicao_do_recurso_invalido", "O critério de atribuição do recurso não é reconhecido")),
        new(BancaErrorCodes.BancaQueJulgaORecursoInvalida, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.banca.banca_que_julga_o_recurso_invalida", "A banca que julga o recurso não é reconhecida")),
    ];

    private static IEnumerable<KeyValuePair<string, DomainErrorMapping>> DaDeclaracaoDaRegra() =>
    [
        new(BancaErrorCodes.ModoDeDeliberacaoInvalido, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.banca.modo_de_deliberacao_invalido", "O modo de deliberação deve ser colegiada com votação ou ato individual")),
        new(BancaErrorCodes.IntegrantesInvalidos, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.banca.integrantes_invalidos", "A banca deve ter ao menos um integrante")),
        new(BancaErrorCodes.SuplentesInvalidos, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.banca.suplentes_invalidos", "O número de suplentes da banca não pode ser negativo")),
        new(BancaErrorCodes.QuorumForaDoIntervalo, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.banca.quorum_fora_do_intervalo", "O quórum deve ficar entre um e o número de integrantes da banca")),
        new(BancaErrorCodes.QuorumIncoerente, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.banca.quorum_incoerente", "Com o encerramento por todos os titulares, o quórum é o número de integrantes")),
        new(BancaErrorCodes.CriterioObrigatorio, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.banca.criterio_obrigatorio", "A deliberação colegiada declara o critério de votação")),
        new(BancaErrorCodes.EncerramentoObrigatorio, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.banca.encerramento_obrigatorio", "A deliberação colegiada declara o encerramento da votação")),
        new(BancaErrorCodes.DesempateObrigatorio, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.banca.desempate_obrigatorio", "O critério de maioria, em banca com mais de um integrante, declara o desempate")),
        new(BancaErrorCodes.DesempateNaoSeAplica, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.banca.desempate_nao_se_aplica", "O desempate só se aplica ao critério de maioria, em banca com mais de um integrante")),
        new(BancaErrorCodes.SemUnanimidadeObrigatoria, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.banca.sem_unanimidade_obrigatoria", "O critério de unanimidade, em banca com mais de um integrante, declara o resultado sem unanimidade")),
        new(BancaErrorCodes.SemUnanimidadeNaoSeAplica, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.banca.sem_unanimidade_nao_se_aplica", "O resultado sem unanimidade só se aplica ao critério de unanimidade, em banca com mais de um integrante")),
        new(BancaErrorCodes.VotacaoDoRecursoIncompleta, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.banca.votacao_do_recurso_incompleta", "A votação do recurso está incompleta")),
    ];

    private static IEnumerable<KeyValuePair<string, DomainErrorMapping>> DaExigenciaNaPublicacao() =>
    [
        new(BancaErrorCodes.VotacaoDoRecursoAindaNaoAceita, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.banca.votacao_do_recurso_ainda_nao_aceita", "O recurso contra o gabarito da prova ainda não é aceito")),
        new(BancaErrorCodes.RegraDeDeliberacaoObrigatoria, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.banca.regra_de_deliberacao_obrigatoria", "A banca não declara a regra de deliberação")),
        new(BancaErrorCodes.IntegrantesAbaixoDoMinimo, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.banca.integrantes_abaixo_do_minimo", "A banca declara menos integrantes que o mínimo exigido")),
        new(BancaErrorCodes.CandidatosAtendidosEmBancaDeRecursos, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.banca.candidatos_atendidos_em_banca_de_recursos", "A banca que julga recurso não define candidatos atendidos")),
        new(BancaErrorCodes.TipoNaoAdmiteInstanciaSuperior, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.banca.tipo_nao_admite_instancia_superior", "O recurso admite instância superior, mas o item avaliado se encerra na 1ª instância")),
        new(BancaErrorCodes.FaseSemBancaDaSegundaInstancia, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.banca.fase_sem_banca_da_segunda_instancia", "O recurso admite instância superior, e a fase não prevê banca que o julgue em 2ª instância")),
        new(BancaErrorCodes.EtapaSemBancaDaSegundaInstancia, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.banca.etapa_sem_banca_da_segunda_instancia", "O recurso admite instância superior, e nem a etapa nem a fase preveem banca que o julgue em 2ª instância")),
        new(BancaErrorCodes.FaseComBancaDaSegundaInstanciaSemRecursoParaJulgar, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.banca.fase_com_banca_da_segunda_instancia_sem_recurso_para_julgar", "A fase prevê banca que julga o recurso em 2ª instância, e não há recurso para ela julgar")),
        new(BancaErrorCodes.EtapaComBancaDaSegundaInstanciaSemRecursoParaJulgar, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.banca.etapa_com_banca_da_segunda_instancia_sem_recurso_para_julgar", "A etapa prevê banca que julga o recurso em 2ª instância, e nenhum recurso da etapa admite instância superior")),
        new(BancaErrorCodes.FaseComMaisDeUmaBancaDaSegundaInstancia, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.banca.fase_com_mais_de_uma_banca_da_segunda_instancia", "A fase prevê mais de uma banca que julga o recurso em 2ª instância")),
        new(BancaErrorCodes.EtapaComMaisDeUmaBancaDaSegundaInstancia, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.banca.etapa_com_mais_de_uma_banca_da_segunda_instancia", "A etapa prevê mais de uma banca que julga o recurso em 2ª instância")),
        new(BancaErrorCodes.RecursoSemBanca, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.cronograma.recurso_sem_banca", "O recurso não tem banca que o julgue em 1ª instância")),
    ];
}
