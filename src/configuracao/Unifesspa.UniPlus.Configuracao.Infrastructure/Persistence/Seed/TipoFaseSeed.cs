namespace Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence.Seed;

using Unifesspa.UniPlus.Configuracao.Domain.Enums;

/// <summary>
/// Fonte única do seed dos quatorze tipos de fase do ciclo de vida de um processo
/// seletivo. Consumida pela configuração EF Core (que materializa as linhas na
/// migration) e pelos testes (que conferem o seed contra esta lista), garantindo
/// uma única definição por fase.
/// </summary>
/// <remarks>
/// <para>
/// O seed tem quatorze fases estruturais; o vocabulário tem quinze. A importação das notas do INEP
/// é cadastrada pelo endpoint administrativo, sem semente (ADR-0062, Emenda 2), primeiro em HML
/// e depois em PRD apenas por ordem do LT. As quatorze existem porque o ciclo do
/// certame as tem, não porque alguém as escolheu. Não há autor a registrar, e por
/// isso entram por migration em vez de endpoint admin — critério da ADR-0062,
/// Emenda 2. O CRUD admin permanece disponível para editar o que é de dado
/// administrável (nome, descrição, base legal); o que é normativo vem daqui.
/// </para>
/// <para>
/// <b>Antes: as arestas nasciam semeadas e os vértices não.</b> O seed de
/// <c>PrecedenciaFase</c> referencia códigos de fase que só existiam se alguém
/// rodasse a carga por API — nenhuma constraint impedia, porque os CHECK de
/// <c>precedencias_entre_fases</c> conferem o código contra o vocabulário, não contra a
/// existência da linha. As duas metades do mesmo grafo seguiam regras opostas.
/// </para>
/// <para>
/// Os <see cref="Guid"/> são fixos determinísticos porque seed precisa de
/// identidade estável entre execuções — mesmo molde de
/// <c>PrecedenciaFaseSeed</c>/<c>CategoriaDocumentoSeed</c>.
/// </para>
/// </remarks>
public static class TipoFaseSeed
{
    // Prefixo determinístico próprio do catálogo de fases, distinto do usado pelas
    // precedências (93ec…) para não confundir identidades entre as duas tabelas do
    // mesmo grafo.
    private static Guid SeedId(int n) =>
        Guid.Parse($"f45e0000-0000-7000-8000-{n:D12}");

    /// <summary>
    /// As quatorze fases, em ordem cronológica aproximada do certame. A ordem aqui é
    /// de leitura: a unicidade é por código, e a ordem real de um processo vem do
    /// grafo de precedências mais o cronograma que o operador monta.
    /// </summary>
    public static IReadOnlyList<TipoFaseSeedItem> Itens { get; } =
    [
        new(SeedId(1), "INSCRICAO", "Inscrição",
            "Período em que o candidato se inscreve no processo seletivo.",
            OrigemDataFase.NoEdital,
            ColetaInscricao: true, AgrupaEtapas: false, PermitePedidoDeReenvio: false,
            BaseLegal: null),

        new(SeedId(2), TipoFaseCatalogo.CodigoSolicitacaoIsencao, "Solicitação de isenção",
            "Janela em que o candidato pede isenção da taxa de inscrição. Abre junto com as inscrições e termina antes delas.",
            OrigemDataFase.NoEdital,
            ColetaInscricao: false, AgrupaEtapas: false, PermitePedidoDeReenvio: false,
            BaseLegal: "Lei nº 12.799/2013", ColetaSolicitacaoIsencao: true),

        new(SeedId(3), "HOMOLOGACAO_INSCRICOES", "Homologação das inscrições",
            "Conferência das inscrições recebidas e publicação de quais foram homologadas.",
            OrigemDataFase.NoEdital,
            ColetaInscricao: false, AgrupaEtapas: false, PermitePedidoDeReenvio: true,
            BaseLegal: null),

        new(SeedId(4), "ENSALAMENTO", "Ensalamento",
            "Distribuição dos candidatos pelos locais de prova.",
            OrigemDataFase.NoEdital,
            ColetaInscricao: false, AgrupaEtapas: false, PermitePedidoDeReenvio: false,
            BaseLegal: null),

        new(SeedId(5), TipoFaseCatalogo.CodigoAvaliacao, "Avaliação",
            "Fase que agrupa as etapas pontuadas do certame.",
            OrigemDataFase.NoEdital,
            ColetaInscricao: false, AgrupaEtapas: true, PermitePedidoDeReenvio: false,
            BaseLegal: null),

        new(SeedId(6), "CLASSIFICACAO", "Classificação",
            "Apuração das notas e ordenação dos candidatos por modalidade.",
            OrigemDataFase.NoEdital,
            ColetaInscricao: false, AgrupaEtapas: false, PermitePedidoDeReenvio: false,
            BaseLegal: null),

        new(SeedId(9), "RESULTADO_FINAL", "Resultado final",
            "Publicação do resultado do processo: o preliminar, o prazo de recurso e o definitivo, na mesma fase.",
            OrigemDataFase.NoEdital,
            ColetaInscricao: false, AgrupaEtapas: false, PermitePedidoDeReenvio: false,
            BaseLegal: null),

        new(SeedId(10), "HETEROIDENTIFICACAO", "Heteroidentificação",
            "Procedimento de heteroidentificação étnico-racial dos candidatos que concorrem por cota.",
            OrigemDataFase.NoEdital,
            ColetaInscricao: false, AgrupaEtapas: false, PermitePedidoDeReenvio: false,
            BaseLegal: "Lei nº 12.711/2012; Portaria Normativa MEC nº 4/2018"),

        new(SeedId(16), "AVALIACAO_BIOPSICOSSOCIAL", "Avaliação biopsicossocial",
            "Avaliação multiprofissional e interdisciplinar que verifica se o candidato com deficiência atende aos requisitos legais para concorrer às vagas reservadas às pessoas com deficiência.",
            OrigemDataFase.NoEdital,
            ColetaInscricao: false, AgrupaEtapas: false, PermitePedidoDeReenvio: false,
            BaseLegal: "Lei nº 13.146/2015, art. 2º §1º e art. 30; Lei nº 12.711/2012 c/c Lei nº 13.409/2016"),

        new(SeedId(11), "HABILITACAO", "Habilitação",
            "Comprovação documental dos requisitos declarados pelo candidato.",
            OrigemDataFase.NoEdital,
            ColetaInscricao: false, AgrupaEtapas: false, PermitePedidoDeReenvio: false,
            BaseLegal: null, OrganizadaEmChamadas: true),

        new(SeedId(12), "HOMOLOGACAO_RESULTADO_FINAL", "Homologação do resultado final",
            "Ato do conselho que homologa o resultado final do processo seletivo.",
            OrigemDataFase.NoEdital,
            ColetaInscricao: false, AgrupaEtapas: false, PermitePedidoDeReenvio: false,
            BaseLegal: null),

        new(SeedId(13), "MATRICULA", "Matrícula",
            "Efetivação do vínculo do candidato aprovado com a instituição.",
            OrigemDataFase.NoEdital,
            ColetaInscricao: false, AgrupaEtapas: false, PermitePedidoDeReenvio: false,
            BaseLegal: null),

        new(SeedId(14), "CONFIRMACAO_INTERESSE_LISTA_ESPERA", "Confirmação de interesse da lista de espera",
            "Etapa em que a pessoa candidata da lista de espera confirma o interesse em continuar concorrendo",
            OrigemDataFase.NaExecucao,
            ColetaInscricao: false, AgrupaEtapas: false, PermitePedidoDeReenvio: false,
            BaseLegal: null),

        new(SeedId(15), "CHAMADA", "Chamada",
            "Convocação dos candidatos da lista de espera para ocupar vagas remanescentes.",
            OrigemDataFase.NaExecucao,
            ColetaInscricao: false, AgrupaEtapas: false, PermitePedidoDeReenvio: false,
            BaseLegal: null),
    ];
}

/// <summary>
/// Definição de uma fase do seed (fonte única), na forma da linha de <c>tipos_de_fase</c>,
/// com os sinalizadores como colunas planas. Não passa pela factory — seed materializa linhas
/// diretamente —, e a coerência com as invariantes de domínio é garantida por
/// teste que submete cada item à <c>TipoFase.Criar</c>.
/// </summary>
public sealed record TipoFaseSeedItem(
    Guid Id,
    string Codigo,
    string Nome,
    string? Descricao,
    OrigemDataFase OrigemData,
    bool ColetaInscricao,
    bool AgrupaEtapas,
    bool PermitePedidoDeReenvio,
    string? BaseLegal,
    bool ColetaSolicitacaoIsencao = false,
    bool OrganizadaEmChamadas = false);
