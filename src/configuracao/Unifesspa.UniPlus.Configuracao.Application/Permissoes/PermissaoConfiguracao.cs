namespace Unifesspa.UniPlus.Configuracao.Application.Permissoes;

using Unifesspa.UniPlus.Authorization.Catalogo;
using Unifesspa.UniPlus.Authorization.Decisao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;

/// <summary>
/// Permissões do módulo Configuração (ADR-0078, ADR-0151). Cada cadastro tem a sua permissão de
/// manutenção, e a de consulta só existe onde a leitura administrativa é restrita; a leitura
/// pública dos cadastros não tem permissão.
/// </summary>
/// <remarks>
/// O valor numérico do membro não sai do processo: o que circula em registro de decisão,
/// resposta da API e frontend é sempre o código.
/// </remarks>
[ModuloDePermissoes("configuracao")]
public enum PermissaoConfiguracao
{
    /// <summary>Manter cadastro da base legal do Fator de Atenuação das Desigualdades de Acesso (FADA).</summary>
    [Permissao(
        "configuracao:base-legal-do-fada:manter",
        "Manter cadastro da base legal do Fator de Atenuação das Desigualdades de Acesso (FADA)",
        "Cria, altera e remove a base legal do Fator de Atenuação das Desigualdades de Acesso (FADA).",
        ClassificacaoDeProtecao.Interno)]
    BaseLegalDoFadaManter = 1,

    /// <summary>Manter cadastro dos calendários de dias úteis.</summary>
    [Permissao(
        "configuracao:calendarios-dias-uteis:manter",
        "Manter cadastro dos calendários de dias úteis",
        "Cria, altera e remove os calendários de dias úteis e os seus dias não úteis.",
        ClassificacaoDeProtecao.Interno)]
    CalendariosDiasUteisManter = 2,

    /// <summary>Manter cadastro dos campi.</summary>
    [Permissao(
        "configuracao:campi:manter",
        "Manter cadastro dos campi",
        "Cria, altera e remove os campi da instituição.",
        ClassificacaoDeProtecao.Interno)]
    CampiManter = 3,

    /// <summary>Manter cadastro das categorias de documento.</summary>
    [Permissao(
        "configuracao:categorias-documento:manter",
        "Manter cadastro das categorias de documento",
        "Cria, altera e remove as categorias de documento.",
        ClassificacaoDeProtecao.Interno)]
    CategoriasDocumentoManter = 4,

    /// <summary>Manter cadastro das condições de atendimento.</summary>
    [Permissao(
        "configuracao:condicoes-atendimento:manter",
        "Manter cadastro das condições de atendimento",
        "Cria, altera e remove as condições de atendimento.",
        ClassificacaoDeProtecao.Interno)]
    CondicoesAtendimentoManter = 5,

    /// <summary>Manter cadastro dos cursos.</summary>
    [Permissao(
        "configuracao:cursos:manter",
        "Manter cadastro dos cursos",
        "Cria, altera e remove os cursos.",
        ClassificacaoDeProtecao.Interno)]
    CursosManter = 6,

    /// <summary>Manter cadastro dos tipos de fase.</summary>
    [Permissao(
        "configuracao:tipos-de-fase:manter",
        "Manter cadastro dos tipos de fase",
        "Cria, altera e remove os tipos de fase dos processos seletivos.",
        ClassificacaoDeProtecao.Interno)]
    TiposFaseManter = 7,

    /// <summary>Manter cadastro dos dados do candidato.</summary>
    [Permissao(
        "configuracao:dados-candidato:manter",
        "Manter cadastro dos dados do candidato",
        "Cria, altera e remove o catálogo de dados do candidato, as suas regras padrão e os seus valores.",
        ClassificacaoDeProtecao.Interno)]
    DadosCandidatoManter = 8,

    /// <summary>Consultar cadastro dos dados do candidato.</summary>
    [Permissao(
        "configuracao:dados-candidato:consultar",
        "Consultar cadastro dos dados do candidato",
        "Consulta na área administrativa o catálogo de dados do candidato, as suas regras padrão e os seus valores, inclusive o que não está ativo ou publicado.",
        ClassificacaoDeProtecao.Interno)]
    DadosCandidatoConsultar = 9,

    /// <summary>Manter cadastro dos locais de oferta.</summary>
    [Permissao(
        "configuracao:locais-oferta:manter",
        "Manter cadastro dos locais de oferta",
        "Cria, altera e remove os locais de oferta.",
        ClassificacaoDeProtecao.Interno)]
    LocaisOfertaManter = 10,

    /// <summary>Manter cadastro das modalidades de concorrência.</summary>
    [Permissao(
        "configuracao:modalidades:manter",
        "Manter cadastro das modalidades de concorrência",
        "Altera o nome, a descrição e a base legal das modalidades de concorrência.",
        ClassificacaoDeProtecao.Interno)]
    ModalidadesManter = 11,

    /// <summary>Manter cadastro dos modelos de formulário.</summary>
    [Permissao(
        "configuracao:modelos-formulario:manter",
        "Manter cadastro dos modelos de formulário",
        "Cria, altera e remove os modelos de formulário de inscrição.",
        ClassificacaoDeProtecao.Interno)]
    ModelosFormularioManter = 12,

    /// <summary>Consultar cadastro dos modelos de formulário.</summary>
    [Permissao(
        "configuracao:modelos-formulario:consultar",
        "Consultar cadastro dos modelos de formulário",
        "Consulta na área administrativa os modelos de formulário de inscrição, inclusive o que não está ativo ou publicado.",
        ClassificacaoDeProtecao.Interno)]
    ModelosFormularioConsultar = 13,

    /// <summary>Manter cadastro das ofertas de curso.</summary>
    [Permissao(
        "configuracao:ofertas-curso:manter",
        "Manter cadastro das ofertas de curso",
        "Cria, altera e remove as ofertas de curso e cadastra, altera e exclui as turmas de ingresso de cada oferta.",
        ClassificacaoDeProtecao.Interno)]
    OfertasCursoManter = 14,

    /// <summary>Manter cadastro dos pesos por área do ENEM.</summary>
    [Permissao(
        "configuracao:pesos-area-enem:manter",
        "Manter cadastro dos pesos por área do ENEM",
        "Cria, altera e remove os pesos por área do ENEM.",
        ClassificacaoDeProtecao.Interno)]
    PesosAreaEnemManter = 15,

    /// <summary>Manter cadastro das precedências entre fases.</summary>
    [Permissao(
        "configuracao:precedencias-fase:manter",
        "Manter cadastro das precedências entre fases",
        "Cria, altera e remove as precedências entre as fases.",
        ClassificacaoDeProtecao.Interno)]
    PrecedenciasFaseManter = 16,

    /// <summary>Manter cadastro dos recursos de acessibilidade.</summary>
    [Permissao(
        "configuracao:recursos-acessibilidade:manter",
        "Manter cadastro dos recursos de acessibilidade",
        "Cria, altera e remove os recursos de acessibilidade.",
        ClassificacaoDeProtecao.Interno)]
    RecursosAcessibilidadeManter = 17,

    /// <summary>Manter cadastro das referências de reserva demográfica.</summary>
    [Permissao(
        "configuracao:referencias-reserva-demografica:manter",
        "Manter cadastro das referências de reserva demográfica",
        "Cria, altera e remove as referências de reserva demográfica.",
        ClassificacaoDeProtecao.Interno)]
    ReferenciasReservaDemograficaManter = 18,

    /// <summary>Manter cadastro dos termos de consentimento.</summary>
    [Permissao(
        "configuracao:termos-consentimento:manter",
        "Manter cadastro dos termos de consentimento",
        "Cria, altera e remove os termos de consentimento, da redação à promoção da versão vigente.",
        ClassificacaoDeProtecao.Interno)]
    TermosConsentimentoManter = 19,

    /// <summary>Manter cadastro dos tipos de banca.</summary>
    [Permissao(
        "configuracao:tipos-banca:manter",
        "Manter cadastro dos tipos de banca",
        "Cria, altera e remove os tipos de banca.",
        ClassificacaoDeProtecao.Interno)]
    TiposBancaManter = 20,

    /// <summary>Manter cadastro dos tipos de deficiência.</summary>
    [Permissao(
        "configuracao:tipos-deficiencia:manter",
        "Manter cadastro dos tipos de deficiência",
        "Cria, altera e remove os tipos de deficiência.",
        ClassificacaoDeProtecao.Interno)]
    TiposDeficienciaManter = 21,

    /// <summary>Manter cadastro dos tipos de documento.</summary>
    [Permissao(
        "configuracao:tipos-documento:manter",
        "Manter cadastro dos tipos de documento",
        "Cria, altera e remove os tipos de documento.",
        ClassificacaoDeProtecao.Interno)]
    TiposDocumentoManter = 22,

    /// <summary>Manter cadastro dos tipos de etapa.</summary>
    [Permissao(
        "configuracao:tipos-etapa:manter",
        "Manter cadastro dos tipos de etapa",
        "Cria, altera e remove os tipos de etapa.",
        ClassificacaoDeProtecao.Interno)]
    TiposEtapaManter = 23,

    /// <summary>Manter cadastro dos tipos de processo seletivo.</summary>
    [Permissao(
        "configuracao:tipos-processo:manter",
        "Manter cadastro dos tipos de processo seletivo",
        "Cria, altera e remove os tipos de processo seletivo.",
        ClassificacaoDeProtecao.Interno)]
    TiposProcessoManter = 24,

    /// <summary>Consultar cadastro dos tipos de processo seletivo.</summary>
    [Permissao(
        "configuracao:tipos-processo:consultar",
        "Consultar cadastro dos tipos de processo seletivo",
        "Consulta na área administrativa os tipos de processo seletivo, inclusive o que não está ativo ou publicado.",
        ClassificacaoDeProtecao.Interno)]
    TiposProcessoConsultar = 25,

    /// <summary>Aprovar a proteção de dados do catálogo.</summary>
    [Permissao(
        "configuracao:protecao-do-catalogo:aprovar",
        "Aprovar a proteção de dados do catálogo",
        "Aprova ou nega, pelo Representante do controlador, a classificação, a finalidade e a hipótese legal de cada tipo de documento e de cada dado do catálogo, e recebe o aviso das solicitações e dos aceites.",
        ClassificacaoDeProtecao.Pessoal,
        BaseLegal = "Lei nº 13.709/2018 (LGPD), art. 7º, II, combinado com o art. 23",
        ReservadaAGovernanca = true)]
    ProtecaoDoCatalogoAprovar = 26,

    /// <summary>Consultar, como Gestor de proteção de dados, a proteção de dados do catálogo, sem decidir.</summary>
    [Permissao(
        "configuracao:protecao-do-catalogo:consultar",
        "Consultar a proteção de dados do catálogo",
        "Consulta a fila, o histórico das decisões e o detalhe da proteção de dados dos tipos de documento e dos dados, e os atos de cada item, com o nome de quem agiu e as justificativas, sem decidir.",
        ClassificacaoDeProtecao.Pessoal,
        BaseLegal = "Lei nº 13.709/2018 (LGPD), art. 7º, II, combinado com o art. 23",
        ReservadaAGovernanca = true)]
    ProtecaoDoCatalogoConsultar = 27,

    /// <summary>Manifestar-se, como Gestor de proteção de dados, sobre a proteção de dados do catálogo, sem decidir.</summary>
    [Permissao(
        "configuracao:protecao-do-catalogo:manifestar",
        "Manifestar-se sobre a proteção de dados do catálogo",
        "Registra manifestação técnica sobre a classificação, a finalidade e a hipótese legal de um item com aprovação solicitada, sem decidir.",
        ClassificacaoDeProtecao.Interno,
        ReservadaAGovernanca = true)]
    ProtecaoDoCatalogoManifestar = 28,

    /// <summary>Manter cadastro dos tipos de conceito da avaliação.</summary>
    [Permissao(
        "configuracao:tipos-conceito:manter",
        "Manter cadastro dos tipos de conceito da avaliação",
        "Cria, altera e remove os tipos de conceito da avaliação, numéricos ou categóricos.",
        ClassificacaoDeProtecao.Interno)]
    TiposConceitoManter = 29,

    /// <summary>Consultar os modelos de formulário para escolher e aplicar o modelo no processo da unidade.</summary>
    [Permissao(
        "configuracao:modelos-formulario:consultar-na-unidade",
        "Consultar modelos de formulário para os processos da unidade",
        "Consulta os modelos de formulário, a apresentação, a pré-visualização e a avaliação simulada, para escolher e aplicar o modelo no processo da unidade da concessão, sem alterar modelo.",
        ClassificacaoDeProtecao.Interno,
        EscopoContextoObrigatorio = [CamposDeContexto.UnidadeProprietariaId])]
    ModelosFormularioConsultarNaUnidade = 30,

    /// <summary>Manter cadastro dos modelos de documento.</summary>
    [Permissao(
        "configuracao:modelos-documento:manter",
        "Manter cadastro dos modelos de documento",
        "Cria, altera, ativa, inativa e consulta os modelos, e envia e retira os arquivos.",
        ClassificacaoDeProtecao.Interno)]
    ModelosDocumentoManter = 31,
    /// <summary>Manter as listas de conferência.</summary>
    [Permissao("configuracao:listas-de-conferencia:manter", "Manter cadastro das listas de conferência",
        "Cria, altera e remove as listas de conferência e os seus itens.", ClassificacaoDeProtecao.Interno)]
    ListasDeConferenciaManter = 32,

    /// <summary>Consultar as listas de conferência.</summary>
    [Permissao("configuracao:listas-de-conferencia:consultar", "Consultar cadastro das listas de conferência",
        "Consulta na área administrativa as listas de conferência e os seus itens, inclusive o que não está ativo.", ClassificacaoDeProtecao.Interno)]
    ListasDeConferenciaConsultar = 33,

    /// <summary>Consultar listas para processos da unidade.</summary>
    [Permissao("configuracao:listas-de-conferencia:consultar-na-unidade", "Consultar listas de conferência para os processos da unidade",
        "Consulta as listas de conferência para escolher a lista da banca do processo da unidade da concessão, sem alterar lista.",
        ClassificacaoDeProtecao.Interno, EscopoContextoObrigatorio = [CamposDeContexto.UnidadeProprietariaId])]
    ListasDeConferenciaConsultarNaUnidade = 34,

    /// <summary>Manter o cadastro de quem pode assinar documentos, na unidade.</summary>
    [Permissao(
        "configuracao:assinantes:manter",
        "Manter o cadastro de quem pode assinar documentos da unidade",
        "Cadastra, altera, transfere, desativa, reativa, remove e consulta as pessoas da unidade que podem assinar documentos, com o CPF mascarado e os contatos, e reenvia o convite de aceite do papel.",
        ClassificacaoDeProtecao.Pessoal,
        BaseLegal = "Lei nº 13.709/2018 (LGPD), art. 7º, III, combinado com o art. 23",
        EscopoContextoObrigatorio = [CamposDeContexto.UnidadeProprietariaId])]
    AssinantesManter = 35,
}
