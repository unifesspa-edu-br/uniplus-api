namespace Unifesspa.UniPlus.Selecao.Application.Permissoes;

using Unifesspa.UniPlus.Authorization.Catalogo;
using Unifesspa.UniPlus.Authorization.Decisao;
using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Contracts;

/// <summary>
/// Permissões do módulo Seleção (ADR-0078, ADR-0151). Acrescentar uma permissão é
/// acrescentar um membro com o seu <see cref="PermissaoAttribute"/>; nada mais é mantido
/// em paralelo.
/// </summary>
/// <remarks>
/// O valor numérico do membro não sai do processo: o que circula em registro de decisão,
/// resposta da API e frontend é sempre o código.
/// </remarks>
[ModuloDePermissoes("selecao")]
public enum PermissaoSelecao
{
    /// <summary>Manter o cadastro único de motivos de decisão, de todos os tipos.</summary>
    [Permissao(
        "selecao:motivos-de-decisao:manter",
        "Manter motivos de decisão",
        "Cria, edita, ativa e desativa os motivos institucionais de decisão de todos os tipos, da isenção da taxa à classificação.",
        ClassificacaoDeProtecao.Interno)]
    MotivosDeDecisaoManter = 1,

    /// <summary>Configurar o processo seletivo em rascunho.</summary>
    [Permissao(
        "selecao:processos:configurar",
        "Configurar processo seletivo",
        "Monta e altera a configuração do processo seletivo em rascunho, nos processos da unidade proprietária.",
        ClassificacaoDeProtecao.Interno,
        EscopoContextoObrigatorio = [CamposDeContexto.UnidadeProprietariaId])]
    ProcessosConfigurar = 2,

    /// <summary>Publicar e retificar o processo seletivo.</summary>
    [Permissao(
        "selecao:processos:publicar",
        "Publicar e retificar processo seletivo",
        "Publica o processo seletivo e conduz a sua retificação, nos processos da unidade proprietária.",
        ClassificacaoDeProtecao.Interno,
        EscopoContextoObrigatorio = [CamposDeContexto.UnidadeProprietariaId])]
    ProcessosPublicar = 3,

    /// <summary>Consultar o acompanhamento administrativo do processo seletivo.</summary>
    [Permissao(
        "selecao:processos:acompanhar",
        "Acompanhar processo seletivo",
        "Consulta o acompanhamento administrativo dos processos seletivos da unidade proprietária.",
        ClassificacaoDeProtecao.Interno,
        EscopoContextoObrigatorio = [CamposDeContexto.UnidadeProprietariaId])]
    ProcessosAcompanhar = 4,

    /// <summary>Consultar as inscrições do processo seletivo.</summary>
    [Permissao(
        "selecao:inscricoes:consultar",
        "Consultar inscrições do processo",
        "Alcança as inscrições dos processos seletivos da unidade proprietária, sem liberar item algum: cada dado e cada documento sai pela permissão da sua classe.",
        ClassificacaoDeProtecao.Interno,
        BaseLegal = "Lei nº 13.709/2018 (LGPD), art. 7º, III",
        EscopoContextoObrigatorio = [CamposDeContexto.UnidadeProprietariaId])]
    InscricoesConsultar = 5,

    /// <summary>Consultar os documentos pessoais das inscrições.</summary>
    [Permissao(
        "selecao:documentos-pessoais:consultar",
        "Consultar documentos pessoais das inscrições",
        "Abre os documentos pessoais enviados nas inscrições dos processos seletivos da unidade proprietária.",
        ClassificacaoDeProtecao.Pessoal,
        BaseLegal = "Lei nº 13.709/2018 (LGPD), art. 7º, III",
        Natureza = NaturezaDoItem.Arquivo,
        EscopoContextoObrigatorio = [CamposDeContexto.UnidadeProprietariaId])]
    DocumentosPessoaisConsultar = 6,

    /// <summary>Consultar os documentos sensíveis das inscrições.</summary>
    [Permissao(
        "selecao:documentos-sensiveis:consultar",
        "Consultar documentos sensíveis das inscrições",
        "Abre os documentos sensíveis, como laudos médicos, enviados nas inscrições dos processos seletivos da unidade proprietária.",
        ClassificacaoDeProtecao.Sensivel,
        BaseLegal = "Lei nº 13.709/2018 (LGPD), art. 11, II, a",
        Natureza = NaturezaDoItem.Arquivo,
        EscopoContextoObrigatorio = [CamposDeContexto.UnidadeProprietariaId])]
    DocumentosSensiveisConsultar = 7,

    /// <summary>Revelar o valor completo de um dado identificador de uma inscrição.</summary>
    [Permissao(
        "selecao:dados-identificadores:revelar",
        "Revelar documento de identificação da inscrição",
        "Ver o número completo de um documento de identificação, um candidato por vez, a pedido, com registro do acesso. Na consulta das inscrições, exige também a permissão de ver o número mascarado; na banca, vale só para o CPF da pessoa candidata do cadastro que a pessoa pode abrir.",
        ClassificacaoDeProtecao.Identificador,
        BaseLegal = "Lei nº 13.709/2018 (LGPD), art. 7º, III",
        EscopoContextoObrigatorio = [CamposDeContexto.UnidadeProprietariaId])]
    DadosIdentificadoresRevelar = 8,

    /// <summary>Manter as obrigatoriedades legais.</summary>
    [Permissao(
        "selecao:obrigatoriedades-legais:manter",
        "Manter obrigatoriedades legais",
        "Cria, edita e desativa as obrigatoriedades legais institucionais que o processo seletivo precisa cumprir.",
        ClassificacaoDeProtecao.Interno)]
    ObrigatoriedadesLegaisManter = 9,

    /// <summary>Consultar o catálogo de regras.</summary>
    [Permissao(
        "selecao:regras-catalogo:consultar",
        "Consultar catálogo de regras",
        "Consulta o catálogo institucional de regras e o esquema de parâmetros de cada uma, usado para montar a configuração do processo.",
        ClassificacaoDeProtecao.Interno)]
    RegrasCatalogoConsultar = 10,

    /// <summary>Consultar os leiautes de arquivo do INEP.</summary>
    [Permissao(
        "selecao:leiautes-inep:consultar",
        "Consultar leiautes de arquivo do INEP",
        "Consulta os leiautes de arquivo do INEP, para escolher na geração do envio e na importação do retorno das notas.",
        ClassificacaoDeProtecao.Interno)]
    LeiautesInepConsultar = 11,

    /// <summary>Gerar o arquivo de envio dos CPFs ao INEP.</summary>
    [Permissao(
        "selecao:envios-inep:gerar",
        "Gerar envio de CPFs ao INEP",
        "Gera o arquivo com os CPFs completos das inscrições enviadas de uma edição do ENEM, na unidade responsável pela fase, quando a pessoa exerce a presidência da banca que consulta o INEP, titular ou vice durante a substituição registrada.",
        ClassificacaoDeProtecao.Identificador,
        BaseLegal = "Lei nº 13.709/2018 (LGPD), art. 7º, III",
        EscopoNaBanca = EscopoNaBanca.Fase,
        VerificacoesDeContexto = [ExercicioDaPresidenciaDaBancaCheck.NomeDaVerificacao])]
    EnviosInepGerar = 12,

    /// <summary>Importar as notas do ENEM e confirmar o fim da importação.</summary>
    [Permissao(
        "selecao:notas-enem:importar",
        "Importar notas do ENEM",
        "Importa o arquivo de retorno do INEP com as notas do ENEM e confirma o fim da importação, na unidade responsável pela fase, quando a pessoa exerce a presidência da banca que consulta o INEP, titular ou vice durante a substituição registrada.",
        ClassificacaoDeProtecao.Pessoal,
        BaseLegal = "Lei nº 13.709/2018 (LGPD), art. 7º, III",
        EscopoNaBanca = EscopoNaBanca.Fase,
        VerificacoesDeContexto = [ExercicioDaPresidenciaDaBancaCheck.NomeDaVerificacao])]
    NotasEnemImportar = 13,

    /// <summary>Consultar os documentos de identificação das inscrições.</summary>
    [Permissao(
        "selecao:documentos-identificadores:consultar",
        "Consultar documentos de identificação das inscrições",
        "Abre os documentos com número que identifica diretamente o titular, como RG, CNH e passaporte, enviados nas inscrições dos processos seletivos da unidade proprietária.",
        ClassificacaoDeProtecao.Identificador,
        BaseLegal = "Lei nº 13.709/2018 (LGPD), art. 7º, III",
        Natureza = NaturezaDoItem.Arquivo,
        EscopoContextoObrigatorio = [CamposDeContexto.UnidadeProprietariaId])]
    DocumentosIdentificadoresConsultar = 14,

    /// <summary>Consultar os documentos internos das inscrições.</summary>
    [Permissao(
        "selecao:documentos-internos:consultar",
        "Consultar documentos internos das inscrições",
        "Abre os documentos de uso interno enviados nas inscrições dos processos seletivos da unidade proprietária.",
        ClassificacaoDeProtecao.Interno,
        Natureza = NaturezaDoItem.Arquivo,
        EscopoContextoObrigatorio = [CamposDeContexto.UnidadeProprietariaId])]
    DocumentosInternosConsultar = 15,

    /// <summary>Consultar os documentos públicos das inscrições.</summary>
    [Permissao(
        "selecao:documentos-publicos:consultar",
        "Consultar documentos públicos das inscrições",
        "Abre os documentos públicos, como artigos publicados, enviados nas inscrições dos processos seletivos da unidade proprietária.",
        ClassificacaoDeProtecao.Publico,
        Natureza = NaturezaDoItem.Arquivo,
        EscopoContextoObrigatorio = [CamposDeContexto.UnidadeProprietariaId])]
    DocumentosPublicosConsultar = 16,

    /// <summary>Consultar os dados públicos das inscrições.</summary>
    [Permissao(
        "selecao:dados-publicos:consultar",
        "Consultar dados públicos das inscrições",
        "Consulta os dados públicos das inscrições dos processos seletivos da unidade proprietária, como o curso e a situação.",
        ClassificacaoDeProtecao.Publico,
        Natureza = NaturezaDoItem.Dado,
        EscopoContextoObrigatorio = [CamposDeContexto.UnidadeProprietariaId])]
    DadosPublicosConsultar = 17,

    /// <summary>Consultar os dados internos das inscrições.</summary>
    [Permissao(
        "selecao:dados-internos:consultar",
        "Consultar dados internos das inscrições",
        "Consulta os dados de uso interno das inscrições dos processos seletivos da unidade proprietária, como o número de inscrição.",
        ClassificacaoDeProtecao.Interno,
        Natureza = NaturezaDoItem.Dado,
        EscopoContextoObrigatorio = [CamposDeContexto.UnidadeProprietariaId])]
    DadosInternosConsultar = 18,

    /// <summary>Consultar os dados pessoais das inscrições.</summary>
    [Permissao(
        "selecao:dados-pessoais:consultar",
        "Consultar dados pessoais das inscrições",
        "Consulta os dados pessoais das inscrições dos processos seletivos da unidade proprietária, como o nome.",
        ClassificacaoDeProtecao.Pessoal,
        BaseLegal = "Lei nº 13.709/2018 (LGPD), art. 7º, III",
        Natureza = NaturezaDoItem.Dado,
        EscopoContextoObrigatorio = [CamposDeContexto.UnidadeProprietariaId])]
    DadosPessoaisConsultar = 19,

    /// <summary>Consultar os dados sensíveis das inscrições.</summary>
    [Permissao(
        "selecao:dados-sensiveis:consultar",
        "Consultar dados sensíveis das inscrições",
        "Consulta os dados sensíveis, como o tipo de deficiência, declarados nas inscrições dos processos seletivos da unidade proprietária.",
        ClassificacaoDeProtecao.Sensivel,
        BaseLegal = "Lei nº 13.709/2018 (LGPD), art. 11, II, a",
        Natureza = NaturezaDoItem.Dado,
        EscopoContextoObrigatorio = [CamposDeContexto.UnidadeProprietariaId])]
    DadosSensiveisConsultar = 20,

    /// <summary>Consultar os dados identificadores mascarados das inscrições.</summary>
    [Permissao(
        "selecao:dados-identificadores:consultar",
        "Consultar documentos de identificação mascarados das inscrições",
        "Ver os números dos documentos de identificação do candidato (CPF, RG, passaporte) mascarados.",
        ClassificacaoDeProtecao.Identificador,
        BaseLegal = "Lei nº 13.709/2018 (LGPD), art. 7º, III",
        Natureza = NaturezaDoItem.Dado,
        EscopoContextoObrigatorio = [CamposDeContexto.UnidadeProprietariaId])]
    DadosIdentificadoresConsultar = 21,

    /// <summary>Emitir o comprovante de inscrição de um candidato.</summary>
    [Permissao(
        "selecao:inscricoes:emitir-comprovante",
        "Emitir comprovante de inscrição",
        "Emite o comprovante de uma inscrição dos processos seletivos da unidade proprietária, inclusive o da inscrição cancelada, com os dados do candidato que o documento reúne. Exige também consultar as inscrições do processo.",
        ClassificacaoDeProtecao.Sensivel,
        BaseLegal = "Lei nº 13.709/2018 (LGPD), art. 11, II, a",
        EscopoContextoObrigatorio = [CamposDeContexto.UnidadeProprietariaId])]
    InscricoesEmitirComprovante = 22,

    /// <summary>Publicar os documentos de uma fase do processo seletivo.</summary>
    [Permissao(
        PermissaoDePublicarDocumentosDaFase.Codigo,
        PermissaoDePublicarDocumentosDaFase.Nome,
        "Envia e publica os documentos da fase do processo seletivo, na unidade responsável pela fase vigente, mesmo quando ela não é a unidade proprietária do processo.",
        ClassificacaoDeProtecao.Interno,
        BaseLegal = PermissaoDePublicarDocumentosDaFase.BaseLegal,
        EscopoContextoObrigatorio = [CamposDeContexto.UnidadeProprietariaId])]
    DocumentosDaFasePublicar = 23,

    /// <summary>Consultar a avaliação de uma inscrição pela banca a que a pessoa está designada.</summary>
    [Permissao(
        "selecao:avaliacoes:consultar",
        "Consultar avaliações das inscrições da banca",
        "Alcança a avaliação de uma inscrição numa etapa, na unidade responsável pela fase, quando a pessoa está designada à banca da etapa. Não libera item algum: cada dado e cada documento sai pela permissão da sua classe.",
        ClassificacaoDeProtecao.Pessoal,
        BaseLegal = "Lei nº 13.709/2018 (LGPD), art. 7º, III",
        EscopoNaBanca = EscopoNaBanca.InscricaoNaEtapa,
        VerificacoesDeContexto = [DesignacaoNaBancaCheck.NomeCanonico])]
    AvaliacoesConsultar = 24,

    /// <summary>Consultar os leiautes de arquivo do INEP para os processos da unidade.</summary>
    [Permissao(
        "selecao:leiautes-inep:consultar-na-unidade",
        "Consultar leiautes de arquivo do INEP para os processos da unidade",
        "Consulta os leiautes de arquivo do INEP, para escolher na geração do envio e na importação do retorno das notas, nos processos da unidade da concessão.",
        ClassificacaoDeProtecao.Interno,
        EscopoContextoObrigatorio = [CamposDeContexto.UnidadeProprietariaId])]
    LeiautesInepConsultarNaUnidade = 25,

    /// <summary>Designar integrantes das bancas.</summary>
    [Permissao(
        "selecao:bancas:designar",
        "Designar integrantes das bancas",
        "Monta a composição, efetiva e revoga designações, registra substituições nas bancas da unidade responsável pela fase e define o modo de distribuição das pessoas entre elas.",
        ClassificacaoDeProtecao.Pessoal,
        BaseLegal = "Lei nº 13.709/2018 (LGPD), art. 7º, III",
        EscopoContextoObrigatorio = [CamposDeContexto.UnidadeProprietariaId])]
    BancasDesignar = 26,

    /// <summary>Consultar a composição das bancas.</summary>
    [Permissao(
        "selecao:bancas:consultar",
        "Consultar bancas do processo",
        "Consulta a composição e a situação das bancas da unidade responsável pela fase.",
        ClassificacaoDeProtecao.Pessoal,
        BaseLegal = "Lei nº 13.709/2018 (LGPD), art. 7º, III",
        EscopoContextoObrigatorio = [CamposDeContexto.UnidadeProprietariaId])]
    BancasConsultar = 27,

    /// <summary>Consultar os lotes de notas do ENEM importados e as inscrições ainda sem linha no retorno do INEP.</summary>
    [Permissao(
        "selecao:lotes-notas-enem:consultar",
        "Consultar lotes de notas do ENEM",
        "Consulta os lotes importados do retorno do INEP e as inscrições que ainda não apareceram em nenhum arquivo da edição, na unidade responsável pela fase, quando a pessoa está designada à banca que consulta o INEP.",
        ClassificacaoDeProtecao.Pessoal,
        BaseLegal = "Lei nº 13.709/2018 (LGPD), art. 7º, III",
        EscopoNaBanca = EscopoNaBanca.Fase,
        VerificacoesDeContexto = [DesignacaoNaBancaCheck.NomeCanonico])]
    LotesDoRetornoDoInepConsultar = 28,

    /// <summary>Consultar os envios ao INEP já gerados.</summary>
    [Permissao(
        "selecao:envios-inep:consultar",
        "Consultar envios ao INEP",
        "Consulta quem gerou cada arquivo de envio ao INEP, quando e com quantos CPFs, na unidade responsável pela fase, quando a pessoa está designada à banca que consulta o INEP.",
        ClassificacaoDeProtecao.Pessoal,
        BaseLegal = "Lei nº 13.709/2018 (LGPD), art. 7º, III",
        EscopoNaBanca = EscopoNaBanca.Fase,
        VerificacoesDeContexto = [DesignacaoNaBancaCheck.NomeCanonico])]
    EnviosDoInepConsultar = 29,

    /// <summary>Emitir, por inscrição, o parecer da homologação das inscrições.</summary>
    [Permissao(
        "selecao:inscricoes:emitir-parecer-de-homologacao-inscricao",
        "Emitir o parecer sobre a inscrição na homologação das inscrições",
        "Emite, por inscrição, o parecer da homologação das inscrições, na unidade responsável pela fase, como titular da banca designada à homologação das inscrições da fase.",
        ClassificacaoDeProtecao.Pessoal,
        BaseLegal = "Lei nº 13.709/2018 (LGPD), art. 7º, III",
        EscopoNaBanca = EscopoNaBanca.Fase,
        VerificacoesDeContexto = [DesignacaoNaBancaCheck.NomeCanonico])]
    InscricoesEmitirParecerDeHomologacaoInscricao = 30,

    /// <summary>Escolher a linha do retorno do INEP por curso.</summary>
    [Permissao(
        "selecao:notas-enem:resolver-conflito",
        "Resolver conflito das notas do ENEM",
        "Escolher a linha do retorno do INEP de cada curso quando a mesma pessoa tem duas linhas",
        ClassificacaoDeProtecao.Pessoal,
        BaseLegal = "Lei nº 13.709/2018 (LGPD), art. 7º, III",
        EscopoNaBanca = EscopoNaBanca.Fase,
        VerificacoesDeContexto = [DesignacaoNaBancaCheck.NomeCanonico])]
    NotasEnemResolverConflito = 31,

    /// <summary>Consultar a classificação das inscrições e o que falta para calculá-la.</summary>
    [Permissao(
        "selecao:classificacao:consultar",
        "Consultar a classificação das inscrições",
        "Consulta a classificação das inscrições do processo seletivo e as pendências que impedem calculá-la, na unidade responsável pela fase do resultado, mesmo quando ela não é a unidade proprietária do processo.",
        ClassificacaoDeProtecao.Pessoal,
        BaseLegal = "Lei nº 13.709/2018 (LGPD), art. 7º, III",
        EscopoContextoObrigatorio = [CamposDeContexto.UnidadeProprietariaId, CamposDeContexto.ProcessoId])]
    ClassificacaoConsultar = 32,

    /// <summary>Pedir o cálculo da classificação das inscrições.</summary>
    [Permissao(
        "selecao:classificacao:calcular",
        "Calcular a classificação das inscrições",
        "Pede o cálculo da classificação das inscrições do processo seletivo, na unidade responsável pela fase do resultado, mesmo quando ela não é a unidade proprietária do processo. Cada cálculo fica registrado e não altera os anteriores.",
        ClassificacaoDeProtecao.Pessoal,
        BaseLegal = "Lei nº 13.709/2018 (LGPD), art. 7º, III",
        EscopoContextoObrigatorio = [CamposDeContexto.UnidadeProprietariaId, CamposDeContexto.ProcessoId])]
    ClassificacaoCalcular = 33,

    /// <summary>Emitir, por inscrição, o parecer sobre a classificação calculada.</summary>
    [Permissao(
        "selecao:inscricoes:emitir-parecer-de-classificacao",
        "Emitir o parecer sobre a inscrição na classificação",
        "Emite, por inscrição, o parecer sobre a classificação calculada, na unidade responsável pela fase, quando a pessoa está designada à banca que avalia a classificação.",
        ClassificacaoDeProtecao.Sensivel,
        BaseLegal = "Lei nº 13.709/2018 (LGPD), art. 11, II, a",
        EscopoContextoObrigatorio =
        [
            CamposDeContexto.UnidadeProprietariaId,
            "processoId",
            CamposDeContexto.FaseId,
            CamposDeContexto.BancaId,
        ],
        VerificacoesDeContexto = [DesignacaoNaBancaCheck.NomeCanonico])]
    InscricoesEmitirParecerDeClassificacao = 34,

    /// <summary>Avaliar os cadastros que a banca recebeu.</summary>
    [Permissao(
        "selecao:avaliacoes:avaliar",
        "Avaliar os cadastros da banca",
        "Vê a lista dos cadastros que a banca recebeu, com o número e o nome de cada pessoa, a situação e com quem cada um está, e assume os disponíveis, na unidade responsável pela fase, quando a pessoa está designada à banca da etapa.",
        ClassificacaoDeProtecao.Sensivel,
        BaseLegal = "Lei nº 13.709/2018 (LGPD), art. 11, II, a",
        EscopoNaBanca = EscopoNaBanca.Etapa,
        VerificacoesDeContexto = [DesignacaoNaBancaCheck.NomeCanonico])]
    AvaliacoesAvaliar = 35,

    /// <summary>Conduzir a avaliação dos cadastros que a banca recebeu.</summary>
    [Permissao(
        "selecao:avaliacoes:conduzir",
        "Conduzir a avaliação dos cadastros da banca",
        "Vê a lista dos cadastros que a banca recebeu, abre qualquer um deles e os atribui e redistribui com justificativa, na unidade responsável pela fase, quando a pessoa está na presidência ou na vice-presidência da banca da etapa ou substitui uma delas.",
        ClassificacaoDeProtecao.Sensivel,
        BaseLegal = "Lei nº 13.709/2018 (LGPD), art. 11, II, a",
        EscopoNaBanca = EscopoNaBanca.Etapa,
        VerificacoesDeContexto = [ConducaoDoTrabalhoDaBancaCheck.NomeDaVerificacao])]
    AvaliacoesConduzir = 36,

    /// <summary>Indicar a banca que analisa cada pessoa convocada.</summary>
    [Permissao(
        "selecao:bancas:indicar",
        "Indicar a banca das pessoas convocadas",
        "Consulta as pessoas convocadas de cada análise, com o nome, a situação e, na avaliação biopsicossocial, o tipo de deficiência, e indica a banca de cada uma, na unidade que cuida das bancas. Consulta também os recursos que aguardam banca, sem o que a pessoa escreveu nem quem a avaliou, e os encaminha ou indica a banca deles.",
        ClassificacaoDeProtecao.Sensivel,
        BaseLegal = "Lei nº 13.709/2018 (LGPD), art. 11, II, a",
        EscopoContextoObrigatorio = [CamposDeContexto.UnidadeProprietariaId])]
    BancasIndicar = 37,

    /// <summary>Julgar, na banca de recurso, os recursos encaminhados a ela.</summary>
    [Permissao(
        "selecao:recursos:julgar",
        "Julgar recursos",
        "Julga os recursos encaminhados à banca de recurso, na unidade responsável pela fase, quando a pessoa está designada à banca.",
        ClassificacaoDeProtecao.Sensivel,
        BaseLegal = "Lei nº 13.709/2018 (LGPD), art. 11, II, a",
        EscopoContextoObrigatorio = [CamposDeContexto.UnidadeProprietariaId, "processoId", CamposDeContexto.FaseId, CamposDeContexto.BancaId],
        VerificacoesDeContexto = [DesignacaoNaBancaCheck.NomeCanonico])]
    RecursosJulgar = 38,

    /// <summary>Presidir o julgamento dos recursos na banca de recurso.</summary>
    [Permissao(
        "selecao:recursos:presidir-julgamento",
        "Presidir o julgamento de recursos",
        "Conduz o julgamento dos recursos na banca de recurso, na unidade responsável pela fase, quando a pessoa está na presidência ou na vice-presidência da banca. O vice não depende de substituição registrada. Durante a substituição conduz o substituto, e não quem está substituído.",
        ClassificacaoDeProtecao.Pessoal,
        BaseLegal = "Lei nº 13.709/2018 (LGPD), art. 7º, III",
        EscopoContextoObrigatorio = [CamposDeContexto.UnidadeProprietariaId, "processoId", CamposDeContexto.FaseId, CamposDeContexto.BancaId],
        VerificacoesDeContexto = [ConducaoDoTrabalhoDaBancaCheck.NomeDaVerificacao])]
    RecursosPresidirJulgamento = 39,

    /// <summary>Consultar as pessoas convocadas para a avaliação biopsicossocial, com a deficiência informada.</summary>
    [Permissao(
        "selecao:convocados-da-avaliacao-biopsicossocial:consultar",
        "Consultar os convocados para a avaliação biopsicossocial",
        "Vê, em cada chamada publicada, quem foi convocado para a avaliação biopsicossocial, com o número da inscrição, o nome, a modalidade e o tipo de deficiência informado, sem CID nem documento, quando a pessoa tem designação vigente numa banca de avaliação biopsicossocial do processo, inclusive como suplente.",
        ClassificacaoDeProtecao.Sensivel,
        BaseLegal = "Lei nº 13.709/2018 (LGPD), art. 11, II, a",
        EscopoContextoObrigatorio =
        [
            CamposDeContexto.UnidadeProprietariaId,
            "processoId",
            CamposDeContexto.FaseId,
            CamposDeContexto.EtapaId,
            CamposDeContexto.BancaId,
        ],
        VerificacoesDeContexto = [IntegranteDaBancaCheck.NomeDaVerificacao])]
    ConvocadosDaAvaliacaoBiopsicossocialConsultar = 41,

    /// <summary>Agendar as sessões das bancas com as pessoas convocadas.</summary>
    [Permissao(
        "selecao:sessoes-da-banca:agendar",
        "Agendar as sessões das bancas",
        "Marca e altera as sessões em que as bancas recebem as pessoas convocadas, escolhe quem participa de cada uma e vê o número de inscrição, o nome, o Gmail do convite, o curso, o local de oferta e a modalidade de quem tem e de quem não tem sessão, na unidade que cuida das bancas. O tipo de deficiência aparece só com a permissão de consultar dados sensíveis. Não abre os links das salas.",
        ClassificacaoDeProtecao.Sensivel,
        BaseLegal = "Lei nº 13.709/2018 (LGPD), art. 11, II, a",
        EscopoNaBanca = EscopoNaBanca.Etapa)]
    SessoesDaBancaAgendar = 42,

    /// <summary>Consultar as sessões da banca a que a pessoa está designada.</summary>
    [Permissao(
        "selecao:sessoes-da-banca:consultar",
        "Consultar as sessões da banca",
        "Vê as sessões da banca, o número de inscrição, o nome, o curso, o local de oferta, a modalidade e o tipo de deficiência de quem participa de cada uma e os links das salas, na unidade que cuida das bancas, quando a pessoa está designada à banca da etapa. Serve para a banca saber quem recebe, quando e onde.",
        ClassificacaoDeProtecao.Sensivel,
        BaseLegal = "Lei nº 13.709/2018 (LGPD), art. 11, II, a",
        EscopoNaBanca = EscopoNaBanca.Etapa,
        VerificacoesDeContexto = [DesignacaoNaBancaCheck.NomeCanonico])]
    SessoesDaBancaConsultar = 43,

    /// <summary>Agendar as sessões da banca que a pessoa conduz.</summary>
    [Permissao(
        "selecao:sessoes-da-banca:conduzir",
        "Agendar as sessões da banca que conduz",
        "Marca e altera as sessões em que a banca recebe as pessoas convocadas, escolhe quem participa de cada uma, vê o número de inscrição, o nome, o Gmail do convite, o curso, o local de oferta, a modalidade e o tipo de deficiência de quem tem e de quem não tem sessão, e informa à mão os links das salas da videoconferência, na unidade que cuida das bancas, quando a pessoa está na presidência ou na vice-presidência da banca da etapa ou substitui uma delas. Serve para a banca organizar o próprio atendimento e não abre os links das salas.",
        ClassificacaoDeProtecao.Sensivel,
        BaseLegal = "Lei nº 13.709/2018 (LGPD), art. 11, II, a",
        EscopoNaBanca = EscopoNaBanca.Etapa,
        VerificacoesDeContexto = [ConducaoDoTrabalhoDaBancaCheck.NomeDaVerificacao])]
    SessoesDaBancaConduzir = 44,

    /// <summary>Definir o prazo da manifestação de interesse na lista de espera, por chamada.</summary>
    [Permissao(
        "selecao:manifestacoes-de-interesse:definir-prazo",
        "Definir prazo da manifestação de interesse",
        "Define, adia e consulta, em cada chamada, o prazo para o candidato confirmar o interesse na lista de espera, na unidade responsável pela fase, mesmo quando ela não é a unidade proprietária do processo.",
        ClassificacaoDeProtecao.Interno,
        EscopoContextoObrigatorio = [CamposDeContexto.UnidadeProprietariaId])]
    ManifestacoesDeInteresseDefinirPrazo = 47,

    /// <summary>Consultar o prazo e as confirmações de interesse na lista de espera, por chamada.</summary>
    [Permissao(
        "selecao:manifestacoes-de-interesse:consultar",
        "Consultar manifestações de interesse",
        "Consulta, em cada chamada, o prazo da manifestação de interesse e alcança as confirmações recebidas, na unidade responsável pela fase, sem liberar item algum: cada dado da inscrição sai pela permissão da sua classe.",
        ClassificacaoDeProtecao.Interno,
        BaseLegal = "Lei nº 13.709/2018 (LGPD), art. 7º, III",
        EscopoContextoObrigatorio = [CamposDeContexto.UnidadeProprietariaId])]
    ManifestacoesDeInteresseConsultar = 48,

    /// <summary>Registrar a presença e a falta nas sessões da banca que a pessoa conduz.</summary>
    [Permissao(
        "selecao:sessoes-da-banca:registrar-presenca",
        "Registrar presença e falta nas sessões da banca",
        "Registra e corrige, com justificativa, a presença ou a falta das pessoas convocadas nas sessões da banca e vê o que já foi registrado, o curso, o local de oferta, a modalidade e o tipo de deficiência de quem participa de cada sessão, na unidade que cuida das bancas, quando a pessoa está na presidência ou na vice-presidência da banca da etapa ou substitui uma delas. Serve para a banca guardar quem compareceu e não permite marcar nem alterar sessões.",
        ClassificacaoDeProtecao.Sensivel,
        BaseLegal = "Lei nº 13.709/2018 (LGPD), art. 11, II, a",
        EscopoNaBanca = EscopoNaBanca.Etapa,
        VerificacoesDeContexto = [ConducaoDoTrabalhoDaBancaCheck.NomeDaVerificacao])]
    SessoesDaBancaRegistrarPresenca = 46,
}
