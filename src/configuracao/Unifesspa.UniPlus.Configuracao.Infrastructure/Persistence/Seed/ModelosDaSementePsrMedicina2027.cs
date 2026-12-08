namespace Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence.Seed;

using System.Text.Json;

using Unifesspa.UniPlus.Configuracao.Application.Commands.ModelosFormulario;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.Services;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;

using static Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence.Seed.SementePsrMedicina2027;

/// <summary>
/// O conteúdo dos modelos de formulário do edital de Medicina 2027: a inscrição, com e sem prova, que
/// partem das mesmas partes e diferem pela cidade de prova e pelo atendimento especializado, e a habilitação. É construído
/// pelos records do domínio; <see cref="ModeloFormulario.Criar"/> o confere ao gravar.
/// </summary>
internal static class ModelosDaSementePsrMedicina2027
{
    private const string Enem = "ENEM";
    private const string Escolaridade = "ESCOLARIDADE";
    private const string ReservaDeVagas = "RESERVA_DE_VAGAS";
    private const string Fator = "FATOR_ATENUACAO";
    private const string Atendimento = "ATENDIMENTO_ESPECIALIZADO";
    private const string CidadeDeProva = "CIDADE_DE_PROVA";
    private const string Conclusao = "CONCLUSAO_ENSINO_MEDIO";
    private const string Familia = "COMPOSICAO_FAMILIAR";

    private const string SolicitaFator = "SOLICITA_FATOR_ATENUACAO";
    private const string Indigena = "INDIGENA";
    private const string Quilombola = "QUILOMBOLA";
    private const string BaixaRenda = "BAIXA_RENDA";
    private const string ConcorrerRenda = "CONCORRER_RENDA";
    private const string SolicitaAtendimento = "SOLICITA_ATENDIMENTO_ESPECIALIZADO";
    private const string CondicaoAtendimento = "CONDICAO_ATENDIMENTO";

    private const string CorRaca = "COR_RACA";
    private const string CorIndigena = "INDIGENA";

    private const string Lactante = "LACTANTE";
    private const string PessoaIdosa = "PESSOA_IDOSA";
    private const string RetiraOAcrescimo = "RETIRA_O_ACRESCIMO";
    private const string Federal = "FEDERAL";
    private const string Resolvido = "RESOLVIDO";
    private const string ReferenciaDeConcurso = "Norma de concurso público adotada como referência; o edital exige o documento na inscrição.";

    /// <summary>As cores ou raças que, com a autodeclaração, dão acesso à cota de pretos, pardos e indígenas.</summary>
    private static IReadOnlyList<string> CoresPretaOuParda { get; } = ["PRETA", "PARDA"];

    /// <summary>A opção pelas cotas da lei, que toda pergunta delas exige.</summary>
    private static CondicaoDnf Optou => Condicao(OpcaoPelasCotasDaLei.Dado, Operador.Igual, true);

    /// <summary>As formas de conclusão de quem cursou o ensino médio, e não o concluiu por certificação.</summary>
    private static IReadOnlyList<string> ConclusoesPorCurso { get; } = [OrigemEscolar.Regular, OrigemEscolar.Eja];

    /// <summary>
    /// O conteúdo da inscrição. O atendimento especializado serve à realização da prova (UNI-REQ-0012):
    /// só o processo com prova pergunta por ele e exige os documentos que o comprovam.
    /// </summary>
    internal static ConteudoDoModelo Inscricao(bool comProva) => new(
        "Inscrição no Processo Seletivo Regular Unificado",
        PaginasDaInscricao(comProva),
        CamposDaInscricao(comProva),
        [Termo(Termos[0], 1), Termo(Termos[1], 2)],
        [],
        [],
        new ConjuntoDeDocumentosDoModelo(comProva ? DocumentosDoAtendimentoEspecializado() : [], []));

    /// <summary>
    /// O conteúdo da habilitação exige o termo de renda conforme a modalidade da convocação.
    /// </summary>
    internal static ConteudoDoModelo Habilitacao() => new(
        "Habilitação no Processo Seletivo Regular Unificado de Medicina 2027",
        PaginasDaHabilitacao(),
        CamposDaHabilitacao(),
        [Termo(Termos[2], 1, exibicao: Se("MODALIDADE_CONVOCACAO", Operador.AlgumDe,
            new[] { CodigoModalidade.LbEp, CodigoModalidade.LbPpi, CodigoModalidade.LbQ, CodigoModalidade.LbPcd }))],
        [OrigemEscolar.DadoFormaDeConclusao],
        [GrupoDaComposicaoFamiliar()]);

    private static ItemDoModelo[] CamposDaInscricao(bool comProva) =>
    [
        .. CamposDoEnemEDaEscolaridade(),
        .. CamposDoPedidoDoFator(),
        .. CamposDoMunicipioDoFator(),
        .. CamposDeDeficiencia(),
        .. CamposDoPertencimento(),
        .. CamposDeConcorrenciaPorCota(),
        .. CamposDeRenda(),
        .. comProva ? CamposDoAtendimento() : Array.Empty<ItemDoModelo>(),
        .. comProva ? [Campo(CidadeDeProva, 121, CidadeDeProva, "Em qual cidade você fará a prova?", TipoDeCampo.EscolhaUnica, null)] : Array.Empty<ItemDoModelo>(),
    ];

    private static PaginaDoModelo[] PaginasDaInscricao(bool comProva) =>
    [
        Secao(Enem, 1, "ENEM", "A edição do ENEM cujas notas você vai usar neste processo seletivo."),
        Secao(Escolaridade, 2, "Ensino médio", "Como você concluiu o ensino médio e onde o cursou."),
        Secao(Fator, 3, "Fator de Atenuação das Desigualdades de Acesso", "Pedido do Fator de Atenuação das Desigualdades de Acesso previsto no edital."),
        Secao(ReservaDeVagas, 4, "Reserva de vagas", "Condições que permitem concorrer às vagas reservadas da Lei nº 12.711/2012 e às ações afirmativas do edital."),
        .. comProva ? [SecaoDoAtendimento()] : Array.Empty<PaginaDoModelo>(),
        .. comProva ? [Secao(CidadeDeProva, 6, "Cidade de prova", "Escolha a cidade onde você fará a prova.")] : Array.Empty<PaginaDoModelo>(),
        Bloco("MODALIDADES", comProva ? 7 : 6, BlocoSistema.ModalidadesCalculadas, "Modalidades de concorrência"),
        Bloco("DOCUMENTOS", comProva ? 8 : 7, BlocoSistema.ComprovacaoDocumental, "Documentos"),
        Bloco("REVISAO", comProva ? 9 : 8, BlocoSistema.RevisaoEAceite, "Revisão e aceite"),
    ];

    private static ItemDoModelo[] CamposDoEnemEDaEscolaridade() =>
    [
        Campo(EdicoesDoEnem.Dado, 100, Enem, "Quais edições do ENEM você vai usar?", TipoDeCampo.EscolhaMultipla,
            "Só aparecem as edições que o edital aceita."),
        Campo(OrigemEscolar.DadoFormaDeConclusao, 101, Escolaridade, "Como você concluiu o ensino médio?", TipoDeCampo.EscolhaUnica, null),
        Campo(OrigemEscolar.DadoOndeCursou, 102, Escolaridade, "Onde você cursou o ensino médio?", TipoDeCampo.EscolhaUnica,
            "A resposta define se você pode concorrer às vagas para quem cursou o ensino médio em escola pública.")
            .ComRestricoes([OpcoesDeOndeCursou()]),
    ];

    /// <summary>
    /// Quem cursou o ensino médio regular ou na EJA pede pelo município em que o cursou; quem concluiu
    /// por certificação informa o município de residência no período, conforme a forma de conclusão.
    /// </summary>
    private static ItemDoModelo[] CamposDoPedidoDoFator() =>
    [
        Campo(SolicitaFator, 103, Fator, "Deseja solicitar o Fator de Atenuação das Desigualdades de Acesso?", TipoDeCampo.SimOuNao,
            "Pode solicitar quem está em uma destas situações: (1) cursou pelo menos um ano do ensino médio presencial, em escola pública ou privada, num dos municípios das regiões intermediárias de Marabá e Redenção listados no edital (contam os períodos de ensino remoto emergencial); ou (2) concluiu o ensino médio por certificação (ENCCEJA, exame de proficiência ou ENEM) e morou pelo menos um ano sem interrupção num desses municípios, entre dezembro de 2024 e dezembro de 2026. A comprovação é pedida na habilitação: histórico escolar ou declaração da escola, na situação 1; conta de água ou de luz, em nome próprio, de seus pais, de cônjuge ou de irmãos, desde que o vínculo seja comprovado por documentos pessoais do titular da conta e da pessoa candidata (mediante 12 comprovantes de residência ininterruptos, no período de dezembro de 2024 a dezembro de 2026, entregues num único arquivo PDF) e o certificado de conclusão por certificação, na situação 2. Quem não comprovar, perde o acréscimo."),
    ];

    private static ItemDoModelo[] CamposDoMunicipioDoFator() =>
    [
        Campo("MUNICIPIO_ENSINO_MEDIO_FATOR_ATENUACAO", 105, Fator, "Em qual município da área de influência você cursou o ensino médio? Se foi em mais de um, informe aquele em que estudou mais tempo.", TipoDeCampo.EscolhaUnica,
            "Vale o município em que você cursou pelo menos um ano do ensino médio, em escola pública ou privada. Só aparecem os municípios que o edital lista.",
            exibicao: SeAlguma([Condicao(SolicitaFator, Operador.Igual, true), Condicao(OrigemEscolar.DadoFormaDeConclusao, Operador.AlgumDe, ConclusoesPorCurso)])),
        Campo("MUNICIPIO_RESIDENCIA_FATOR_ATENUACAO", 106, Fator, "Em qual município da área de abrangência você residiu no período? Se foi em mais de um, informe aquele em que residiu mais tempo.", TipoDeCampo.EscolhaUnica,
            "Como você concluiu o ensino médio por certificação, deverá comprovar residência ininterrupta de 12 meses na região no período de dezembro de 2024 a dezembro de 2026.",
            exibicao: SeAlguma([Condicao(SolicitaFator, Operador.Igual, true), Condicao(OrigemEscolar.DadoFormaDeConclusao, Operador.AlgumDe, OrigemEscolar.Certificacoes)])),
    ];

    private static ItemDoModelo[] CamposDeDeficiencia() =>
    [
        Campo("PCD", 107, ReservaDeVagas, "Você é pessoa com deficiência?", TipoDeCampo.SimOuNao,
            "A deficiência é comprovada por laudo, conforme o edital."),
        Campo("TIPO_DEFICIENCIA", 108, ReservaDeVagas, "Quais são os seus tipos de deficiência?", TipoDeCampo.EscolhaMultipla,
            "Marque todos os que se aplicam a você. Quem tem deficiência múltipla marca cada uma delas.",
            exibicao: Se("PCD", Operador.Igual, true)),
        Campo("CONCORRER_PCD", 109, ReservaDeVagas, "Deseja concorrer às vagas para pessoas com deficiência?", TipoDeCampo.SimOuNao, null,
            exibicao: Se("PCD", Operador.Igual, true)),
        Campo(OpcaoPelasCotasDaLei.DadoConcorrerEscolaPublica, 110, ReservaDeVagas, "Deseja concorrer às vagas para quem cursou o ensino médio em escola pública?", TipoDeCampo.SimOuNao, null,
            exibicao: Se(OrigemEscolar.DadoEgresso, Operador.Igual, true)),
    ];

    /// <summary>
    /// As perguntas das cotas da lei só se fazem a quem optou por elas (UNI-REQ-0073), e a elegibilidade
    /// vem antes da opção por concorrer: o pertencimento indígena, de quem se declarou indígena na cor ou
    /// raça, e a autodeclaração quilombola, de quem tem qualquer outra cor ou raça, vêm antes da PPI e da
    /// cota de quilombolas.
    /// </summary>
    private static ItemDoModelo[] CamposDoPertencimento() =>
    [
        Campo(Indigena, 111, ReservaDeVagas, "Você pertence a um povo indígena?", TipoDeCampo.SimOuNao,
            "O pertencimento é comprovado na habilitação, conforme o edital.",
            exibicao: SeAlguma([Optou, Condicao(CorRaca, Operador.Igual, CorIndigena)])),
        Campo(Quilombola, 112, ReservaDeVagas, "Você se autodeclara quilombola?", TipoDeCampo.SimOuNao,
            "Quem é quilombola pode ter qualquer cor ou raça, exceto a raça indígena. As vagas para pretos e pardos são para quem informou essa cor ou raça em Dados do candidato.",
            exibicao: SeAlguma([Optou, Condicao(CorRaca, Operador.Diferente, CorIndigena)])),
    ];

    /// <summary>Concorre à PPI quem se declarou preto ou pardo, ou indígena com o pertencimento.</summary>
    private static ItemDoModelo[] CamposDeConcorrenciaPorCota() =>
    [
        Campo("CONCORRER_PPI", 113, ReservaDeVagas, "Deseja concorrer às vagas para pretos, pardos e indígenas?", TipoDeCampo.SimOuNao,
            "Para quem se autodeclara preto, pardo ou indígena.",
            exibicao: SeAlguma(
                [Optou, Condicao(CorRaca, Operador.AlgumDe, CoresPretaOuParda)],
                [Optou, Condicao(CorRaca, Operador.Igual, CorIndigena), Condicao(Indigena, Operador.Igual, true)])),
        Campo("CONCORRER_Q", 114, ReservaDeVagas, "Deseja concorrer às vagas para quilombolas?", TipoDeCampo.SimOuNao, null,
            exibicao: SeAlguma([Optou, Condicao(Quilombola, Operador.Igual, true)])),
    ];

    private static ItemDoModelo[] CamposDeRenda() =>
    [
        Campo(BaixaRenda, 115, ReservaDeVagas, "A renda da sua família é de até um salário mínimo por pessoa?", TipoDeCampo.SimOuNao,
            "Some a renda bruta mensal de todos da família e divida pelo número de pessoas. A renda é comprovada na habilitação.",
            exibicao: SeAlguma([Optou])),
        Campo(ConcorrerRenda, 116, ReservaDeVagas, "Deseja concorrer às vagas com critério de renda?", TipoDeCampo.SimOuNao, null,
            exibicao: SeAlguma([Optou, Condicao(BaixaRenda, Operador.Igual, true)])),
    ];

    private static PaginaDoModelo SecaoDoAtendimento() =>
        Secao(Atendimento, 5, "Atendimento especializado", "Pedido de atendimento especializado nas etapas presenciais do processo seletivo.");

    /// <summary>
    /// Atendimento especializado não é só de quem tem deficiência (UNI-REQ-0026): quem pede escolhe a
    /// condição e o recurso entre os que o processo oferta; a condição fora da lista é descrita.
    /// </summary>
    private static ItemDoModelo[] CamposDoAtendimento() =>
    [
        Campo(SolicitaAtendimento, 117, Atendimento, "Você precisa de atendimento especializado em alguma etapa presencial do processo?", TipoDeCampo.SimOuNao,
            "Por exemplo, por deficiência, gestação, amamentação, idade ou transtorno de aprendizagem."),
        Campo(CondicaoAtendimento, 118, Atendimento, "Em quais condições você se enquadra?", TipoDeCampo.EscolhaMultipla,
            "Marque todas as que se aplicam a você.",
            exibicao: Se(SolicitaAtendimento, Operador.Igual, true)),
        Campo("DESCRICAO_OUTRA_CONDICAO_ATENDIMENTO", 119, Atendimento, "Descreva a sua condição específica", TipoDeCampo.Texto,
            "Diga qual é a condição, em poucas palavras.",
            exibicao: Se(CondicaoAtendimento, Operador.Igual, CondicaoForaDaLista))
            .ComFormato("LIVRE").ComRestricoes([new TamanhoTexto(null, LimiteDaDescricaoDaOutraCondicao)]),
        Campo("RECURSO_ACESSIBILIDADE", 120, Atendimento, "De quais recursos você vai precisar nas etapas presenciais?", TipoDeCampo.EscolhaMultipla,
            "Só aparecem os recursos que o processo oferece. Marque todos de que você precisa.",
            exibicao: Se(SolicitaAtendimento, Operador.Igual, true)),
    ];

    /// <summary>
    /// O conjunto padrão de documentos da inscrição (UNI-REQ-0026, UNI-REQ-0170): o CEPS só concede o
    /// atendimento especializado a quem comprova a condição, e o documento comprova a condição, não o
    /// recurso. Toda condição que o processo oferece pede o laudo médico, menos a lactante, que apresenta
    /// a certidão de nascimento da criança, e a pessoa idosa, cuja idade vem do cadastro. Para quem
    /// solicita atendimento o documento é obrigatório: sem ele, a inscrição não é enviada; o documento
    /// enviado e indeferido na análise tira o atendimento e mantém a inscrição. As normas são de concurso
    /// público, adotadas como referência; exigir o documento já na inscrição é regra do edital.
    /// </summary>
    private static DocumentoExigidoDoModelo[] DocumentosDoAtendimentoEspecializado() =>
        [LaudoMedicoDeCadaCondicao(), CertidaoDeNascimentoDaLactante()];

    /// <summary>
    /// Um laudo por condição: o CEPS defere ou indefere cada comprovação por si, e quem declara mais de
    /// uma condição apresenta o laudo de cada uma. As condições vêm do atendimento especializado do processo, e a que o
    /// administrador cadastrar depois também pede o laudo.
    /// </summary>
    private static DocumentoExigidoDoModelo LaudoMedicoDeCadaCondicao() =>
        new("INSCRICAO", "LAUDO_MEDICO", SeAlguma([Condicao(SolicitaAtendimento, Operador.Igual, true)]),
            new IndeferimentoDoDocumentoDoModelo(Obrigatorio: true, RetiraOAcrescimo, BasesLegaisDoLaudo()),
            RequisitosDoDocumentoDoModelo.AindaNaoEscolhidos,
            new ExigenciaPorOpcao(CondicaoAtendimento, [Lactante, PessoaIdosa]));

    private static DocumentoExigidoDoModelo CertidaoDeNascimentoDaLactante() =>
        new("INSCRICAO", "CERTIDAO_NASCIMENTO",
            SeAlguma([Condicao(SolicitaAtendimento, Operador.Igual, true), Condicao(CondicaoAtendimento, Operador.Igual, Lactante)]),
            new IndeferimentoDoDocumentoDoModelo(
                Obrigatorio: true, RetiraOAcrescimo, [new("Lei nº 13.872/2019, art. 2º, § 2º", Federal, Resolvido, ReferenciaDeConcurso)]),
            RequisitosDoDocumentoDoModelo.AindaNaoEscolhidos);

    private static BaseLegalDoModelo[] BasesLegaisDoLaudo() =>
    [
        new("Lei nº 13.146/2015 (Lei Brasileira de Inclusão)", Federal, Resolvido, null),
        new("Decreto nº 9.508/2018, na redação do Decreto nº 9.546/2018", Federal, Resolvido, ReferenciaDeConcurso),
        new("Decreto nº 3.298/1999", Federal, Resolvido, ReferenciaDeConcurso),
    ];

    private static PaginaDoModelo[] PaginasDaHabilitacao() =>
    [
        Secao(Conclusao, 1, "Conclusão do ensino médio e vínculos", "Situação da conclusão do ensino médio e vínculos com outras instituições."),
        Secao(Familia, 2, "Composição familiar", "Destina-se a quem foi convocado em vaga com critério de renda: informe as pessoas que compõem o seu grupo familiar, incluindo você."),
        Bloco("DOCUMENTOS", 3, BlocoSistema.ComprovacaoDocumental, "Documentos"),
        Bloco("REVISAO", 4, BlocoSistema.RevisaoEAceite, "Revisão e aceite"),
    ];

    private static ItemDoModelo[] CamposDaHabilitacao() =>
    [
        Campo("CERTIFICADO_EM_EMITIDO", 1, Conclusao, "Seu certificado de conclusão do ensino médio já foi emitido?", TipoDeCampo.SimOuNao,
            "Se ainda não, apresente a declaração de conclusão e o termo de responsabilidade.",
            exibicao: Se(OrigemEscolar.DadoFormaDeConclusao, Operador.Igual, OrigemEscolar.Regular)),
        Campo("HABILITACAO_POR_PROCURADOR", 2, Conclusao, "Outra pessoa fará a habilitação em seu nome, por procuração?", TipoDeCampo.SimOuNao,
            "O procurador apresenta a procuração e o próprio documento de identificação."),
        Campo("VINCULO_OUTRA_IES_PUBLICA_OU_PROUNI", 3, Conclusao, "Você tem matrícula ativa em outra instituição pública de ensino superior ou bolsa do ProUni?", TipoDeCampo.SimOuNao, null),
    ];

    private static GrupoDoModelo GrupoDaComposicaoFamiliar() =>
        new(Familia, 4, Familia, "Membros da composição familiar",
            new OcorrenciasDoGrupo(Minimo: 1, Maximo: null, IncluiCandidato: true),
            new ExibicaoEObrigatoriedade(null, Obrigatoriedade.Sempre),
            [
                Campo(IdadeDoMembro.Nascimento, 1, null, "Data de nascimento", TipoDeCampo.Data, null),
                Campo(CandidatoComoMembro.DadoParentesco, 2, null, "Vínculo com você", TipoDeCampo.EscolhaUnica, null)
                    .ComRestricoes([OpcoesDeVinculo()]),
                Campo("CATEGORIA_RENDA_MEMBRO_FAMILIA", 3, null, "Fontes de renda desta pessoa", TipoDeCampo.EscolhaMultipla,
                    "Marque todas. Elas definem os documentos de renda a apresentar."),
            ]);

    private static PaginaDoModelo Secao(string codigo, int ordem, string titulo, string descricao) =>
        new(codigo, ordem, TipoPaginaFormulario.Secao, null, titulo, descricao, null, null);

    private static PaginaDoModelo Bloco(string codigo, int ordem, BlocoSistema bloco, string titulo) =>
        new(codigo, ordem, TipoPaginaFormulario.Bloco, bloco, titulo, null, null, null);

    private static ItemDoModelo Campo(
        string dado, int ordem, string? pagina, string rotulo, TipoDeCampo tipo, string? ajuda, PredicadoDnf? exibicao = null) =>
        new(dado, ordem, pagina, new ApresentacaoDoCampo(rotulo, tipo, ajuda), null, new RegrasDoCampo(exibicao, Obrigatoriedade.Sempre, []));

    private static ItemDoModelo ComFormato(this ItemDoModelo item, string formato) => item with { Formato = formato };

    private static ItemDoModelo ComRestricoes(this ItemDoModelo item, IReadOnlyList<RestricaoValor> restricoes) =>
        item with { Regras = new RegrasDoCampo(item.Regras.Exibicao, item.Regras.Obrigatoriedade, restricoes, item.Regras.Impedimento) };

    private static OpcoesPermitidas OpcoesDeVinculo()
    {
        string[] menores = ["MENOR_SOB_GUARDA", "MENOR_SOB_TUTELA"];
        string[] maiores = ["PESSOA_SOB_CURATELA"];
        Guid dado = DadoValorDominioSeed.DadoCandidatoId(CandidatoComoMembro.DadoParentesco);
        string[] demais = [.. DadoValorDominioSeed.Itens.Where(i => i.DadoCandidatoId == dado && i.Ativo
            && !menores.Contains(i.Codigo, StringComparer.Ordinal) && !maiores.Contains(i.Codigo, StringComparer.Ordinal)).Select(i => i.Codigo)];
        return new([new(null, demais), new(Se(IdadeDoMembro.Maioridade, Operador.Igual, false), menores),
            new(Se(IdadeDoMembro.Maioridade, Operador.Igual, true), maiores)]);
    }

    /// <summary>
    /// Onde cursou oferece "Concluí por certificação" só a quem respondeu que concluiu por
    /// certificação; as demais opções, a todos.
    /// </summary>
    private static OpcoesPermitidas OpcoesDeOndeCursou() =>
        new([
            new OpcoesCondicionadas(null, OrigemEscolar.OndeCursouSemCertificacao),
            new OpcoesCondicionadas(
                Se(OrigemEscolar.DadoFormaDeConclusao, Operador.AlgumDe, OrigemEscolar.Certificacoes),
                [OrigemEscolar.ConcluiuPorCertificacao]),
        ]);

    private static TermoDoModelo Termo(TermoDaSemente termo, int ordem, PredicadoDnf? exibicao = null) =>
        new(SqlDaSemente.CodigoDoTermo(termo, Declaracao), ordem, termo.TermoId, termo.VersaoId, new ExibicaoEObrigatoriedade(exibicao, Obrigatoriedade.Sempre));

    /// <summary>A condição única "dado operador valor", como predicado de uma cláusula só.</summary>
    private static PredicadoDnf Se<T>(string dado, Operador operador, T valor) => SeAlguma([Condicao(dado, operador, valor)]);

    /// <summary>O predicado que vale quando todas as condições de alguma das cláusulas valem.</summary>
    private static PredicadoDnf SeAlguma(params CondicaoDnf[][] clausulas) =>
        Declaracao.Exigir(
            PredicadoDnf.CriarDeCondicoesAgrupadas([.. clausulas.SelectMany(static (condicoes, i) => condicoes.Select(c => (i + 1, c)))]),
            $"predicado sobre {string.Join(", ", clausulas.SelectMany(static c => c).Select(static c => c.Dado).Distinct(StringComparer.Ordinal))}");

    private static CondicaoDnf Condicao<T>(string dado, Operador operador, T valor) =>
        Declaracao.Exigir(CondicaoDnf.Criar(dado, operador, JsonSerializer.SerializeToElement(valor)), $"condição sobre {dado}");
}
