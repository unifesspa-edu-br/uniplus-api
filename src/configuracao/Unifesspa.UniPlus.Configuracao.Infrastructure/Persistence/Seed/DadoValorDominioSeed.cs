namespace Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence.Seed;

using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Services;

/// <summary>
/// Fonte única do seed de <c>opcoes_dos_dados</c> (ADR-0116): a descrição por
/// valor dos dados categóricos <b>estáticos</b> desta colheita —
/// <c>COR_RACA</c> (6), <c>SEXO</c> (3), <c>SEXO_CIVIL</c> (2), <c>IDENTIDADE_GENERO</c> (6), <c>ORIENTACAO_SEXUAL</c> (6), <c>NACIONALIDADE</c> (3), <c>PARENTESCO_MEMBRO_FAMILIA</c> (23),
/// <c>CATEGORIA_RENDA_MEMBRO_FAMILIA</c> (12), <c>ESTADO_CIVIL</c> (6), <c>RG_ORGAO_EMISSOR</c> (12), <c>TIPO_ENDERECO</c> (7) e a origem
/// escolar, <c>FORMA_CONCLUSAO_EM</c> (5) e <c>ONDE_CURSOU_EM</c> (12). Consumida pela
/// configuração EF Core (<c>HasData</c> na migration) e pelos testes de
/// integração, mesmo papel de <see cref="DadoCandidatoSeed"/> para o pai.
/// </summary>
/// <remarks>
/// <c>MODALIDADE</c>, <c>CONDICAO_ATENDIMENTO</c> e <c>RECURSO_ACESSIBILIDADE</c> são
/// categóricos de <b>escopo-processo</b> — não têm linhas aqui; seu domínio vem do cadastro vivo
/// (Modalidade, CondicaoAtendimentoEspecializado, RecursoAcessibilidade) via projeção do
/// processo. <c>TIPO_DEFICIENCIA</c> também não tem linhas: seus valores são os tipos do
/// cadastro de tipos de deficiência, que o leitor do catálogo entrega como valores do dado.
/// </remarks>
public static class DadoValorDominioSeed
{
    // Prefixo determinístico próprio de DadoValorDominio, distinto do prefixo
    // "fa700000" do DadoCandidato pai — para não confundir identidades entre tabelas.
    private static Guid SeedId(int n) =>
        Guid.Parse($"fa70d000-0000-7000-8000-{n:D12}");

    internal static Guid DadoCandidatoId(string codigo) =>
        DadoCandidatoSeed.Itens.Single(item => item.Codigo == codigo).Id;

    private static readonly Guid FormaDeConclusao = DadoCandidatoId(OrigemEscolar.DadoFormaDeConclusao);

    private static readonly Guid OndeCursou = DadoCandidatoId(OrigemEscolar.DadoOndeCursou);

    private static readonly Guid OrgaoEmissor = DadoCandidatoId("RG_ORGAO_EMISSOR");

    private static readonly Guid SexoCivil = DadoCandidatoId("SEXO_CIVIL");

    private static readonly Guid IdentidadeDeGenero = DadoCandidatoId("IDENTIDADE_GENERO");

    private static readonly Guid OrientacaoSexual = DadoCandidatoId("ORIENTACAO_SEXUAL");

    private const string PrefiroNaoInformar = "PREFIRO_NAO_INFORMAR";

    /// <summary>
    /// As linhas do seed (6 COR_RACA + 3 SEXO + 2 SEXO_CIVIL + 6 IDENTIDADE_GENERO + 6 ORIENTACAO_SEXUAL + 3 NACIONALIDADE + 23 PARENTESCO_MEMBRO_FAMILIA + 6 ESTADO_CIVIL
    /// + 12 CATEGORIA_RENDA_MEMBRO_FAMILIA + 12 RG_ORGAO_EMISSOR + 7 TIPO_ENDERECO + 5 FORMA_CONCLUSAO_EM + 12 ONDE_CURSOU_EM).
    /// </summary>
    public static IReadOnlyList<DadoValorDominioSeedItem> Itens { get; } =
    [
        new(SeedId(83), DadoCandidatoId("DOCUMENTO_IDENTIFICACAO"), "RG", "RG", 0, true),
        new(SeedId(84), DadoCandidatoId("DOCUMENTO_IDENTIFICACAO"), "CIN", "CIN", 1, true),
        new(SeedId(85), DadoCandidatoId("DOCUMENTO_IDENTIFICACAO"), "CNH", "CNH", 2, true),
        new(SeedId(86), DadoCandidatoId("DOCUMENTO_IDENTIFICACAO"), "CARTEIRA_DE_TRABALHO", "Carteira de trabalho", 3, true),
        new(SeedId(87), DadoCandidatoId("DOCUMENTO_IDENTIFICACAO"), "CARTEIRA_CONSELHO_PROFISSIONAL", "Carteira profissional emitida por conselho", 4, true),
        new(SeedId(88), DadoCandidatoId("DOCUMENTO_IDENTIFICACAO"), "PASSAPORTE", "Passaporte", 5, true),
        new(SeedId(89), DadoCandidatoId("DOCUMENTO_IDENTIFICACAO"), "IDENTIDADE_FUNCIONAL", "Carteira de identificação funcional", 6, true),
        new(SeedId(90), DadoCandidatoId("DOCUMENTO_IDENTIFICACAO"), "IDENTIDADE_MILITAR", "Identidade militar", 7, true),

        // ── COR_RACA ───────────────────────────────────────────────────────
        // A descrição é o nome da opção; a orientação, o que o candidato precisa saber sobre ela.
        new(SeedId(1), DadoCandidatoId("COR_RACA"), "BRANCA", "Branca", 0, true),
        new(SeedId(2), DadoCandidatoId("COR_RACA"), "PRETA", "Preta", 1, true,
            "Quem concorre às vagas para pretos e pardos passa pela heteroidentificação da Unifesspa (Lei 12.711/2012)."),
        new(SeedId(3), DadoCandidatoId("COR_RACA"), "PARDA", "Parda", 2, true,
            "Quem concorre às vagas para pretos e pardos passa pela heteroidentificação da Unifesspa (Lei 12.711/2012)."),
        new(SeedId(4), DadoCandidatoId("COR_RACA"), "AMARELA", "Amarela", 3, true,
            "Pessoa de origem asiática."),
        new(SeedId(5), DadoCandidatoId("COR_RACA"), "INDIGENA", "Indígena", 4, true,
            "Pessoa que se reconhece como pertencente a um povo indígena."),
        new(SeedId(6), DadoCandidatoId("COR_RACA"), "NAO_INFORMADO", "Prefiro não informar", 5, false,
            "Sem essa informação, você não concorre às vagas reservadas por cor ou raça."),

        // ── SEXO ───────────────────────────────────────────────────────────
        new(SeedId(7), DadoCandidatoId("SEXO"), "FEMININO", "Feminino", 0, true),
        new(SeedId(8), DadoCandidatoId("SEXO"), "MASCULINO", "Masculino", 1, true),
        new(SeedId(9), DadoCandidatoId("SEXO"), "INTERSEXO", "Intersexo", 2, true,
            "Pessoa com variação natural das características sexuais."),

        // ── NACIONALIDADE ────────────────────────────────────────────────
        new(SeedId(10), DadoCandidatoId("NACIONALIDADE"), "NATO", "Brasileiro nato", 0, true,
            "Nascido no Brasil ou nas condições previstas pela Constituição."),
        new(SeedId(11), DadoCandidatoId("NACIONALIDADE"), "NATURALIZADO", "Brasileiro naturalizado", 1, true,
            "Com processo de naturalização reconhecido."),
        new(SeedId(12), DadoCandidatoId("NACIONALIDADE"), "ESTRANGEIRO", "Estrangeiro", 2, true),

        // ── PARENTESCO_MEMBRO_FAMILIA ───────────────────────────────────────────────────
        // A relação de cada membro com o candidato; o próprio candidato é o membro que o grupo que
        // o inclui identifica.
        new(SeedId(13), DadoCandidatoId(CandidatoComoMembro.DadoParentesco), CandidatoComoMembro.ProprioCandidato, "O próprio candidato", 0, true),
        new(SeedId(14), DadoCandidatoId(CandidatoComoMembro.DadoParentesco), "CONJUGE_OU_COMPANHEIRO", "Cônjuge ou companheiro(a)", 1, true),
        new(SeedId(16), DadoCandidatoId(CandidatoComoMembro.DadoParentesco), "PAI_OU_MAE", "Pai ou mãe", 2, true),
        new(SeedId(147), DadoCandidatoId(CandidatoComoMembro.DadoParentesco), "FILHO", "Filho(a)", 3, true),
        new(SeedId(17), DadoCandidatoId(CandidatoComoMembro.DadoParentesco), "PADRASTO_OU_MADRASTA", "Padrasto ou madrasta", 4, true),
        new(SeedId(148), DadoCandidatoId(CandidatoComoMembro.DadoParentesco), "ENTEADO", "Enteado(a)", 5, true,
            "Filho ou filha do cônjuge ou companheiro(a) da pessoa candidata."),
        new(SeedId(21), DadoCandidatoId(CandidatoComoMembro.DadoParentesco), "SOGRO", "Sogro ou sogra", 6, true),
        new(SeedId(22), DadoCandidatoId(CandidatoComoMembro.DadoParentesco), "GENRO_OU_NORA", "Genro ou nora", 7, true),
        new(SeedId(18), DadoCandidatoId(CandidatoComoMembro.DadoParentesco), "IRMAO", "Irmão ou irmã", 8, true),
        new(SeedId(19), DadoCandidatoId(CandidatoComoMembro.DadoParentesco), "AVO", "Avô ou avó", 9, true),
        new(SeedId(20), DadoCandidatoId(CandidatoComoMembro.DadoParentesco), "NETO", "Neto(a)", 10, true),
        new(SeedId(157), DadoCandidatoId(CandidatoComoMembro.DadoParentesco), "CUNHADO", "Cunhado(a)", 11, true),
        new(SeedId(152), DadoCandidatoId(CandidatoComoMembro.DadoParentesco), "BISNETO", "Bisneto(a)", 12, true),
        new(SeedId(154), DadoCandidatoId(CandidatoComoMembro.DadoParentesco), "TIO", "Tio(a)", 13, true),
        new(SeedId(155), DadoCandidatoId(CandidatoComoMembro.DadoParentesco), "SOBRINHO", "Sobrinho(a)", 14, true),
        new(SeedId(156), DadoCandidatoId(CandidatoComoMembro.DadoParentesco), "PRIMO", "Primo(a)", 15, true),
        new(SeedId(23), DadoCandidatoId(CandidatoComoMembro.DadoParentesco), "OUTRO_PARENTE", "Outro parente", 16, true),
        new(SeedId(149), DadoCandidatoId(CandidatoComoMembro.DadoParentesco), "MENOR_SOB_GUARDA", "Menor sob guarda", 17, true,
            "Pessoa com menos de 18 anos que está sob a sua guarda ou a de alguém da família, por decisão judicial."),
        new(SeedId(150), DadoCandidatoId(CandidatoComoMembro.DadoParentesco), "MENOR_SOB_TUTELA", "Menor sob tutela", 18, true,
            "Pessoa com menos de 18 anos sob a tutela da pessoa candidata ou de alguém da família, por decisão judicial."),
        new(SeedId(153), DadoCandidatoId(CandidatoComoMembro.DadoParentesco), "PESSOA_SOB_CURATELA", "Pessoa sob curatela", 19, true,
            "Pessoa maior de idade sob a curatela da pessoa candidata ou de alguém da família, por decisão judicial."),
        new(SeedId(151), DadoCandidatoId(CandidatoComoMembro.DadoParentesco), "RESPONSAVEL_LEGAL", "Responsável legal (guardião(ã), tutor(a) ou curador(a))", 20, true,
            "Pessoa que tem a guarda, a tutela ou a curatela da pessoa candidata, por decisão judicial."),
        new(SeedId(24), DadoCandidatoId(CandidatoComoMembro.DadoParentesco), "NAO_PARENTE", "Sem parentesco (agregado ou convivente)", 21, true,
            "Pessoa sem parentesco com a pessoa candidata que integra o grupo familiar, como agregado ou convivente."),
        new(SeedId(15), DadoCandidatoId(CandidatoComoMembro.DadoParentesco), "FILHO_OU_ENTEADO", "Filho(a) ou enteado(a)", 22, false),

        new(SeedId(91), DadoCandidatoId("CATEGORIA_RENDA_MEMBRO_FAMILIA"), "ASSALARIADO", "Assalariado", 0, true),
        new(SeedId(92), DadoCandidatoId("CATEGORIA_RENDA_MEMBRO_FAMILIA"), "ATIVIDADE_RURAL", "Atividade rural", 1, true),
        new(SeedId(93), DadoCandidatoId("CATEGORIA_RENDA_MEMBRO_FAMILIA"), "APOSENTADO_OU_PENSIONISTA", "Aposentado ou pensionista", 2, true),
        new(SeedId(94), DadoCandidatoId("CATEGORIA_RENDA_MEMBRO_FAMILIA"), "AUTONOMO_OU_PROFISSIONAL_LIBERAL", "Autônomo ou profissional liberal", 3, true),
        new(SeedId(95), DadoCandidatoId("CATEGORIA_RENDA_MEMBRO_FAMILIA"), "ALUGUEL_OU_ARRENDAMENTO", "Renda de aluguel ou arrendamento", 4, true),
        new(SeedId(96), DadoCandidatoId("CATEGORIA_RENDA_MEMBRO_FAMILIA"), "SEM_RENDA", "Sem renda", 5, true),
        new(SeedId(97), DadoCandidatoId("CATEGORIA_RENDA_MEMBRO_FAMILIA"), "DESEMPREGADO", "Desempregado", 6, true),
        new(SeedId(143), DadoCandidatoId("CATEGORIA_RENDA_MEMBRO_FAMILIA"), "TRABALHO_INFORMAL_OU_ESPORADICO", "Trabalho informal ou esporádico", 7, true),
        new(SeedId(144), DadoCandidatoId("CATEGORIA_RENDA_MEMBRO_FAMILIA"), "COMERCIANTE_OU_EMPRESARIO", "Comerciante ou empresário", 8, true),
        new(SeedId(145), DadoCandidatoId("CATEGORIA_RENDA_MEMBRO_FAMILIA"), "MEI", "Microempreendedor individual (MEI)", 9, true),
        new(SeedId(146), DadoCandidatoId("CATEGORIA_RENDA_MEMBRO_FAMILIA"), "PENSAO_ALIMENTICIA_OU_AUXILIO_TERCEIROS", "Pensão alimentícia ou auxílio financeiro de terceiros", 10, true),
        new(SeedId(158), DadoCandidatoId("CATEGORIA_RENDA_MEMBRO_FAMILIA"), "TRABALHADOR_DO_LAR", "Trabalhador(a) do lar", 11, true),

        // ── ESTADO_CIVIL ─────────────────────────────────────────────────
        new(SeedId(27), DadoCandidatoId("ESTADO_CIVIL"), "SOLTEIRO", "Solteiro(a)", 0, true),
        new(SeedId(28), DadoCandidatoId("ESTADO_CIVIL"), "CASADO", "Casado(a)", 1, true),
        new(SeedId(29), DadoCandidatoId("ESTADO_CIVIL"), "UNIAO_ESTAVEL", "Em união estável", 2, true),
        new(SeedId(30), DadoCandidatoId("ESTADO_CIVIL"), "SEPARADO", "Separado(a) judicialmente", 3, true),
        new(SeedId(31), DadoCandidatoId("ESTADO_CIVIL"), "DIVORCIADO", "Divorciado(a)", 4, true),
        new(SeedId(32), DadoCandidatoId("ESTADO_CIVIL"), "VIUVO", "Viúvo(a)", 5, true),

        // ── RG_ORGAO_EMISSOR ─────────────────────────────────────────────
        // O órgão que emitiu o RG. Quem escolhe "Outro" escreve o nome do órgão.
        new(SeedId(57), OrgaoEmissor, "SSP", "Secretaria de Segurança Pública (SSP)", 0, true),
        new(SeedId(58), OrgaoEmissor, "PC", "Polícia Civil (PC)", 1, true),
        new(SeedId(59), OrgaoEmissor, "DETRAN", "Departamento Estadual de Trânsito (DETRAN)", 2, true),
        new(SeedId(60), OrgaoEmissor, "IFP", "Instituto Félix Pacheco (IFP)", 3, true),
        new(SeedId(61), OrgaoEmissor, "PM", "Polícia Militar (PM)", 4, true),
        new(SeedId(62), OrgaoEmissor, "CBM", "Corpo de Bombeiros Militar (CBM)", 5, true),
        new(SeedId(63), OrgaoEmissor, "EB", "Exército Brasileiro (EB)", 6, true),
        new(SeedId(64), OrgaoEmissor, "MB", "Marinha do Brasil (MB)", 7, true),
        new(SeedId(65), OrgaoEmissor, "FAB", "Força Aérea Brasileira (FAB)", 8, true),
        new(SeedId(66), OrgaoEmissor, "DPF", "Departamento de Polícia Federal (DPF)", 9, true),
        new(SeedId(67), OrgaoEmissor, "MRE", "Ministério das Relações Exteriores (MRE)", 10, true),
        new(SeedId(68), OrgaoEmissor, "OUTRO", "Outro", 11, true),

        // ── CIN_ORGAO_EMISSOR ──
        new(SeedId(98), DadoCandidatoId("CIN_ORGAO_EMISSOR"), "SSP", "Secretaria de Segurança Pública (SSP)", 0, true),
        new(SeedId(99), DadoCandidatoId("CIN_ORGAO_EMISSOR"), "PC", "Polícia Civil (PC)", 1, true),
        new(SeedId(100), DadoCandidatoId("CIN_ORGAO_EMISSOR"), "DETRAN", "Departamento Estadual de Trânsito (DETRAN)", 2, true),
        new(SeedId(101), DadoCandidatoId("CIN_ORGAO_EMISSOR"), "IFP", "Instituto Félix Pacheco (IFP)", 3, true),
        new(SeedId(102), DadoCandidatoId("CIN_ORGAO_EMISSOR"), "PM", "Polícia Militar (PM)", 4, true),
        new(SeedId(103), DadoCandidatoId("CIN_ORGAO_EMISSOR"), "CBM", "Corpo de Bombeiros Militar (CBM)", 5, true),
        new(SeedId(104), DadoCandidatoId("CIN_ORGAO_EMISSOR"), "EB", "Exército Brasileiro (EB)", 6, true),
        new(SeedId(105), DadoCandidatoId("CIN_ORGAO_EMISSOR"), "MB", "Marinha do Brasil (MB)", 7, true),
        new(SeedId(106), DadoCandidatoId("CIN_ORGAO_EMISSOR"), "FAB", "Força Aérea Brasileira (FAB)", 8, true),
        new(SeedId(107), DadoCandidatoId("CIN_ORGAO_EMISSOR"), "DPF", "Departamento de Polícia Federal (DPF)", 9, true),
        new(SeedId(108), DadoCandidatoId("CIN_ORGAO_EMISSOR"), "MRE", "Ministério das Relações Exteriores (MRE)", 10, true),
        new(SeedId(109), DadoCandidatoId("CIN_ORGAO_EMISSOR"), "OUTRO", "Outro", 11, true),

        // ── CNH_ORGAO_EMISSOR ──
        new(SeedId(110), DadoCandidatoId("CNH_ORGAO_EMISSOR"), "DETRAN", "Departamento Estadual de Trânsito (DETRAN)", 0, true),
        new(SeedId(111), DadoCandidatoId("CNH_ORGAO_EMISSOR"), "OUTRO", "Outro", 1, true),

        // ── PASSAPORTE_ORGAO_EMISSOR ──
        new(SeedId(112), DadoCandidatoId("PASSAPORTE_ORGAO_EMISSOR"), "DPF", "Polícia Federal", 0, true),
        new(SeedId(113), DadoCandidatoId("PASSAPORTE_ORGAO_EMISSOR"), "REPARTICAO_CONSULAR", "Repartição consular (consulado ou embaixada)", 1, true),
        new(SeedId(114), DadoCandidatoId("PASSAPORTE_ORGAO_EMISSOR"), "MRE", "Ministério das Relações Exteriores (passaporte diplomático e oficial)", 2, true),
        new(SeedId(115), DadoCandidatoId("PASSAPORTE_ORGAO_EMISSOR"), "OUTRO", "Outro", 3, true),

        // ── CARTEIRA_DE_TRABALHO_ORGAO_EMISSOR ──
        new(SeedId(116), DadoCandidatoId("CARTEIRA_DE_TRABALHO_ORGAO_EMISSOR"), "MTE", "Ministério do Trabalho e Emprego", 0, true),
        new(SeedId(117), DadoCandidatoId("CARTEIRA_DE_TRABALHO_ORGAO_EMISSOR"), "OUTRO", "Outro", 1, true),

        // ── CARTEIRA_CONSELHO_PROFISSIONAL_ORGAO_EMISSOR ──
        new(SeedId(118), DadoCandidatoId("CARTEIRA_CONSELHO_PROFISSIONAL_ORGAO_EMISSOR"), "OAB", "Ordem dos Advogados do Brasil (OAB)", 0, true),
        new(SeedId(119), DadoCandidatoId("CARTEIRA_CONSELHO_PROFISSIONAL_ORGAO_EMISSOR"), "CRM", "Conselho Regional de Medicina (CRM)", 1, true),
        new(SeedId(120), DadoCandidatoId("CARTEIRA_CONSELHO_PROFISSIONAL_ORGAO_EMISSOR"), "CREA", "Conselho Regional de Engenharia e Agronomia (CREA)", 2, true),
        new(SeedId(121), DadoCandidatoId("CARTEIRA_CONSELHO_PROFISSIONAL_ORGAO_EMISSOR"), "CRC", "Conselho Regional de Contabilidade (CRC)", 3, true),
        new(SeedId(122), DadoCandidatoId("CARTEIRA_CONSELHO_PROFISSIONAL_ORGAO_EMISSOR"), "COREN", "Conselho Regional de Enfermagem (COREN)", 4, true),
        new(SeedId(123), DadoCandidatoId("CARTEIRA_CONSELHO_PROFISSIONAL_ORGAO_EMISSOR"), "CRO", "Conselho Regional de Odontologia (CRO)", 5, true),
        new(SeedId(124), DadoCandidatoId("CARTEIRA_CONSELHO_PROFISSIONAL_ORGAO_EMISSOR"), "CRF", "Conselho Regional de Farmácia (CRF)", 6, true),
        new(SeedId(125), DadoCandidatoId("CARTEIRA_CONSELHO_PROFISSIONAL_ORGAO_EMISSOR"), "CRP", "Conselho Regional de Psicologia (CRP)", 7, true),
        new(SeedId(126), DadoCandidatoId("CARTEIRA_CONSELHO_PROFISSIONAL_ORGAO_EMISSOR"), "CRN", "Conselho Regional de Nutricionistas (CRN)", 8, true),
        new(SeedId(127), DadoCandidatoId("CARTEIRA_CONSELHO_PROFISSIONAL_ORGAO_EMISSOR"), "CREFITO", "Conselho Regional de Fisioterapia e Terapia Ocupacional (CREFITO)", 9, true),
        new(SeedId(128), DadoCandidatoId("CARTEIRA_CONSELHO_PROFISSIONAL_ORGAO_EMISSOR"), "CRMV", "Conselho Regional de Medicina Veterinária (CRMV)", 10, true),
        new(SeedId(129), DadoCandidatoId("CARTEIRA_CONSELHO_PROFISSIONAL_ORGAO_EMISSOR"), "CRBIO", "Conselho Regional de Biologia (CRBio)", 11, true),
        new(SeedId(130), DadoCandidatoId("CARTEIRA_CONSELHO_PROFISSIONAL_ORGAO_EMISSOR"), "CRQ", "Conselho Regional de Química (CRQ)", 12, true),
        new(SeedId(131), DadoCandidatoId("CARTEIRA_CONSELHO_PROFISSIONAL_ORGAO_EMISSOR"), "CRA", "Conselho Regional de Administração (CRA)", 13, true),
        new(SeedId(132), DadoCandidatoId("CARTEIRA_CONSELHO_PROFISSIONAL_ORGAO_EMISSOR"), "CREF", "Conselho Regional de Educação Física (CREF)", 14, true),
        new(SeedId(133), DadoCandidatoId("CARTEIRA_CONSELHO_PROFISSIONAL_ORGAO_EMISSOR"), "CRESS", "Conselho Regional de Serviço Social (CRESS)", 15, true),
        new(SeedId(134), DadoCandidatoId("CARTEIRA_CONSELHO_PROFISSIONAL_ORGAO_EMISSOR"), "CAU", "Conselho de Arquitetura e Urbanismo (CAU)", 16, true),
        new(SeedId(135), DadoCandidatoId("CARTEIRA_CONSELHO_PROFISSIONAL_ORGAO_EMISSOR"), "CRECI", "Conselho Regional de Corretores de Imóveis (CRECI)", 17, true),
        new(SeedId(136), DadoCandidatoId("CARTEIRA_CONSELHO_PROFISSIONAL_ORGAO_EMISSOR"), "OUTRO", "Outro", 18, true),

        // ── IDENTIDADE_MILITAR_ORGAO_EMISSOR ──
        new(SeedId(137), DadoCandidatoId("IDENTIDADE_MILITAR_ORGAO_EMISSOR"), "EB", "Exército", 0, true),
        new(SeedId(138), DadoCandidatoId("IDENTIDADE_MILITAR_ORGAO_EMISSOR"), "MB", "Marinha", 1, true),
        new(SeedId(139), DadoCandidatoId("IDENTIDADE_MILITAR_ORGAO_EMISSOR"), "FAB", "Aeronáutica", 2, true),
        new(SeedId(140), DadoCandidatoId("IDENTIDADE_MILITAR_ORGAO_EMISSOR"), "PM", "Polícia Militar", 3, true),
        new(SeedId(141), DadoCandidatoId("IDENTIDADE_MILITAR_ORGAO_EMISSOR"), "CBM", "Corpo de Bombeiros Militar", 4, true),
        new(SeedId(142), DadoCandidatoId("IDENTIDADE_MILITAR_ORGAO_EMISSOR"), "OUTRO", "Outro", 5, true),

        // ── TIPO_ENDERECO ────────────────────────────────────────────────
        // O tipo de localidade da residência; aldeia, comunidade tradicional e quilombo pedem o nome.
        new(SeedId(33), DadoCandidatoId("TIPO_ENDERECO"), "URBANO", "Zona urbana", 0, true),
        new(SeedId(34), DadoCandidatoId("TIPO_ENDERECO"), "RURAL", "Zona rural", 1, true),
        new(SeedId(35), DadoCandidatoId("TIPO_ENDERECO"), "ALDEIA", "Aldeia indígena", 2, true),
        new(SeedId(36), DadoCandidatoId("TIPO_ENDERECO"), "COMUNIDADE", "Comunidade tradicional", 3, true,
            "Comunidade ribeirinha, extrativista, de pescadores ou outra comunidade tradicional."),
        new(SeedId(37), DadoCandidatoId("TIPO_ENDERECO"), "QUILOMBO", "Quilombo", 4, true),
        new(SeedId(38), DadoCandidatoId("TIPO_ENDERECO"), "VILA", "Vila", 5, true),
        new(SeedId(39), DadoCandidatoId("TIPO_ENDERECO"), "OUTRO", "Outro", 6, true),

        // ── FORMA_CONCLUSAO_EM ───────────────────────────────────────────
        // Como o candidato concluiu o ensino médio (UNI-REQ-0148).
        new(SeedId(40), FormaDeConclusao, OrigemEscolar.Regular, "Ensino médio regular", 0, true),
        new(SeedId(41), FormaDeConclusao, OrigemEscolar.Eja, "Educação de Jovens e Adultos (EJA)", 1, true),
        new(SeedId(42), FormaDeConclusao, OrigemEscolar.Encceja, "Certificação pelo ENCCEJA", 2, true),
        new(SeedId(43), FormaDeConclusao, OrigemEscolar.Proficiencia, "Exame de proficiência dos sistemas estaduais de ensino", 3, true),
        new(SeedId(44), FormaDeConclusao, OrigemEscolar.Enem, "Certificação pelo ENEM", 4, true),

        // ── ONDE_CURSOU_EM ───────────────────────────────────────────────
        // Onde o candidato cursou o ensino médio (UNI-REQ-0148). A parte em escola privada com bolsa
        // integral é separada das demais partes fora da rede pública, porque a isenção da taxa a
        // equipara à escola pública e as cotas não.
        new(SeedId(45), OndeCursou, OrigemEscolar.SomentePublica, "Somente em escola pública", 0, true,
            "Todos os anos que você cursou, mesmo que tenha concluído por certificação sem cursar todos."),
        new(SeedId(46), OndeCursou, OrigemEscolar.ComunitariaDoCampo, "Escola comunitária do campo conveniada com o poder público", 1, true),
        new(SeedId(47), OndeCursou, OrigemEscolar.PrivadaComBolsaIntegral, "Escola privada com bolsa integral", 2, true),
        new(SeedId(48), OndeCursou, OrigemEscolar.PrivadaComBolsaParcial, "Escola privada com bolsa parcial", 3, true),
        new(SeedId(49), OndeCursou, OrigemEscolar.Privada, "Escola privada", 4, true),
        new(SeedId(50), OndeCursou, OrigemEscolar.PublicaEPrivadaComBolsaIntegral,
            "Parte em escola pública e parte em escola privada com bolsa integral", 5, true),
        new(SeedId(51), OndeCursou, OrigemEscolar.PublicaEForaDaRede,
            "Parte na rede pública (escola pública ou comunitária do campo conveniada) e parte fora dela, nos demais casos", 6, true,
            "A parte fora da rede pública em escola privada sem bolsa integral, no Sistema S ou no exterior."),
        new(SeedId(52), OndeCursou, OrigemEscolar.PublicaEComunitaria,
            "Parte em escola pública e parte em escola comunitária do campo conveniada", 7, true),
        new(SeedId(53), OndeCursou, OrigemEscolar.SistemaS, "Sistema S", 8, true,
            "Escolas do SESI, SENAI, SESC, SENAC e demais serviços sociais autônomos."),
        new(SeedId(54), OndeCursou, OrigemEscolar.Exterior, "Exterior", 9, true),
        new(SeedId(55), OndeCursou, OrigemEscolar.MaisDeUmForaDaRede, "Mais de um tipo de escola fora da rede pública", 10, true,
            "Escola privada, Sistema S ou exterior, sem passar pela rede pública."),
        new(SeedId(56), OndeCursou, OrigemEscolar.ConcluiuPorCertificacao, "Concluí por certificação", 11, true,
            "Para quem concluiu pelo ENCCEJA, por exame de proficiência ou pelo ENEM sem frequentar o ensino médio."),

        // ── SEXO_CIVIL ─────────────────────────────────────────────────────
        new(SeedId(69), SexoCivil, "FEMININO", "Feminino", 0, true),
        new(SeedId(70), SexoCivil, "MASCULINO", "Masculino", 1, true),

        // ── IDENTIDADE_GENERO ──────────────────────────────────────────────
        new(SeedId(71), IdentidadeDeGenero, "PESSOA_CIS", "Pessoa cisgênero", 0, true,
            "Pessoa que nasceu com sexo biológico feminino e se identifica como mulher, ou que nasceu com sexo biológico masculino e se identifica como homem."),
        new(SeedId(72), IdentidadeDeGenero, "PESSOA_TRANSGENERO", "Pessoa transgênero", 1, true,
            "Pessoa cuja identidade de gênero difere, em diversos graus, do sexo biológico."),
        new(SeedId(73), IdentidadeDeGenero, "TRAVESTI", "Travesti", 2, true,
            "Pessoa do sexo masculino que usa roupas e adota formas de expressão de gênero feminino, mas que não necessariamente deseja mudar suas características primárias."),
        new(SeedId(74), IdentidadeDeGenero, "TRANSEXUAL", "Transexual", 3, true,
            "Pessoa que busca ou passa por uma transição social, que pode incluir tratamentos hormonais ou cirúrgicos, a fim de se assemelhar à sua identidade de gênero."),
        new(SeedId(75), IdentidadeDeGenero, "PESSOA_NAO_BINARIA", "Pessoa não binária", 4, true,
            "Pessoa que não se reconhece nem como homem, nem como mulher."),
        new(SeedId(76), IdentidadeDeGenero, PrefiroNaoInformar, "Prefiro não informar", 5, true),

        // ── ORIENTACAO_SEXUAL ──────────────────────────────────────────────
        new(SeedId(77), OrientacaoSexual, "HETEROSSEXUAL", "Heterossexual", 0, true,
            "Pessoa que se sente atraída e se relaciona com pessoas do sexo oposto."),
        new(SeedId(78), OrientacaoSexual, "HOMOSSEXUAL", "Homossexual", 1, true,
            "Pessoa que se sente atraída e se relaciona com pessoas do mesmo sexo."),
        new(SeedId(79), OrientacaoSexual, "BISSEXUAL", "Bissexual", 2, true,
            "Pessoa que se sente atraída e se relaciona com pessoas de ambos os sexos."),
        new(SeedId(80), OrientacaoSexual, "ASSEXUAL", "Assexual", 3, true,
            "Pessoa que não se sente atraída ou não se relaciona sexualmente."),
        new(SeedId(81), OrientacaoSexual, "PANSEXUAL", "Pansexual", 4, true,
            "Pessoa que se sente atraída e se relaciona com pessoas, independentemente do sexo ou da identidade de gênero."),
        new(SeedId(82), OrientacaoSexual, PrefiroNaoInformar, "Prefiro não informar", 5, true),
    ];
}

/// <summary>
/// Definição de uma linha do seed de <see cref="Domain.Entities.DadoValorDominio"/>
/// (fonte única), sempre de dado de sistema. Não passa pela factory: o seed materializa as linhas
/// diretamente, e o dado de sistema não recebe valor por <c>DadoCandidato.AdicionarValorDominio</c>.
/// A unicidade do código é garantida pelo índice único de banco e pelo teste do seed.
/// </summary>
public sealed record DadoValorDominioSeedItem(
    Guid Id,
    Guid DadoCandidatoId,
    string Codigo,
    string Descricao,
    int Ordem,
    bool Ativo,
    string? Orientacao = null);
