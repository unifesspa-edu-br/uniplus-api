namespace Unifesspa.UniPlus.Selecao.Application.DTOs;

using Domain.Enums;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Regras.Enums;

/// <summary>Projeção de leitura de <c>ProdutoDaFase</c> — o que a fase publica e o papel de cada publicação.</summary>
/// <param name="Papel">Código (<c>PRELIMINAR</c>/<c>DEFINITIVO</c>) e rótulo do papel, ou nulo quando o ato não é resultado.</param>
public sealed record ProdutoDaFaseDto(Guid Id, string AtoCodigo, CodigoComRotulo<PapelDaPublicacaoPrevista>? Papel, [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] string? BancaResponsavelChave = null, [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<string>? BancasQuePublicamChaves = null);

/// <summary>Projeção de leitura de <c>CategoriaJulgada</c> — uma categoria de documento dos candidatos atendidos pela banca.</summary>
public sealed record CategoriaJulgadaDto(Guid Id, Guid CategoriaDocumentoOrigemId, string Codigo);

/// <summary>Projeção de leitura de <c>BancaRequerida</c>.</summary>
/// <param name="Id">Identidade permanente da banca: o cliente a devolve ao regravar a fase, para a banca continuar sendo a mesma.</param>
/// <param name="Chave">Chave local permanente da banca no documento.</param>
/// <param name="PosicaoNoTipo">Posição da banca entre as do mesmo tipo na fase, a partir de 1.</param>
/// <param name="Codigo">O código do tipo de banca, com o rótulo que a tela mostra.</param>
/// <param name="Nome">Nome do tipo de banca congelado na declaração: o cliente o exibe como veio.</param>
/// <param name="Papel">O papel do tipo de banca congelado na declaração: o que a banca faz no processo.</param>
/// <param name="ExigeDuasOuMaisBancas">A marca de duas ou mais bancas que o tipo tinha no cadastro; não impede a publicação.</param>
/// <param name="EncerraRecursoNaPrimeiraInstancia">Se o recurso julgado por essa banca termina na 1ª instância.</param>
/// <param name="TiposDeDecisaoJulgados">As decisões que a banca julga, congeladas na declaração; vazia quando o papel não avalia o mérito.</param>
/// <param name="RegraDeDeliberacao">Nula enquanto o rascunho não a declara; a publicação a exige.</param>
/// <param name="CandidatosAtendidos">
/// As categorias de documento que a banca julga — o que a distingue de outra banca do
/// mesmo tipo na mesma fase. Vazio quando o tipo já identifica a banca sozinho.
/// </param>
public sealed record BancaRequeridaDto(
    Guid Id,
    string Chave,
    Guid TipoBancaOrigemId,
    CodigoComRotulo<TipoDeBanca> Codigo,
    int PosicaoNoTipo,
    string Nome,
    CodigoComRotulo<PapelDaBanca> Papel,
    bool ExigeDuasOuMaisBancas,
    bool EncerraRecursoNaPrimeiraInstancia,
    IReadOnlyList<CodigoComRotulo<TipoMotivoDeDecisao>> TiposDeDecisaoJulgados,
    RegraDeDeliberacaoDto? RegraDeDeliberacao,
    IReadOnlyList<CategoriaJulgadaDto> CandidatosAtendidos, CodigoComRotulo<ConsequenciaDoDescumprimento>? ConsequenciaDaAusencia = null,
    int? LimiteDeCadastrosPorAvaliador = null, CodigoComRotulo<FormaDeAtribuicaoAosAvaliadores>? FormaDeAtribuicaoAosAvaliadores = null,
    IReadOnlyList<string>? ModalidadesDaConvocacao = null,
    IReadOnlyList<ItemDeConferenciaDto>? ItensDeConferencia = null,
    SessaoDaBancaDto? FormaDaSessao = null, DeclaracaoDeParticipacaoDto? DeclaracaoDeParticipacao = null)
{
    /// <summary>Indica se quem avaliou fica impedido de julgar o recurso; ausente significa que o autor não declarou.</summary>
    public bool? ImpedeQuemAvaliouDeJulgarORecurso { get; init; }
    /// <summary>Quem recebe o recurso quando uma só pessoa decide; nulo significa não declarado.</summary>
    public string? CriterioDeAtribuicaoDoRecurso { get; init; }
    /// <summary>Se a presidência pode redesignar análise já atribuída; nulo significa não declarado.</summary>
    public bool? PresidenciaPodeRedesignarAnalise { get; init; }
    /// <summary>Se a presidência pode redesignar recurso já atribuído; nulo significa não declarado.</summary>
    public bool? PresidenciaPodeRedesignarRecurso { get; init; }
    /// <summary>Quem julga o recurso contra a decisão desta banca; nulo significa não declarado.</summary>
    public string? BancaQueJulgaORecurso { get; init; }
}

/// <summary>Projeção de leitura de <c>ParametrosRegraPrazoRecurso</c>.</summary>
/// <param name="PrazoValor">Valor do prazo de interposição do recurso na 1ª instância.</param>
/// <param name="PrazoUnidade">Unidade do prazo de interposição.</param>
/// <param name="AdmiteInstanciaSuperior">Se o recurso admite instância superior.</param>
/// <param name="PrazoSegundaInstanciaValor">Valor do prazo na 2ª instância; nulo quando o recurso não admite instância superior.</param>
/// <param name="PrazoSegundaInstanciaUnidade">Unidade do prazo na 2ª instância; nula quando o recurso não admite instância superior.</param>
/// <param name="EfeitoSuspensivo">Efeito suspensivo do recurso na 1ª instância.</param>
/// <param name="QuemPodeRecorrer">Quem pode recorrer, entre as três opções do edital.</param>
/// <param name="GuardaDaVaga">Se a vaga em disputa fica guardada enquanto o recurso corre.</param>
/// <param name="FormularioCodigo">Código do formulário preenchido para recorrer.</param>
/// <param name="FormaDeAberturaDoRecurso">Como o recurso é aberto, com código e rótulo; nulo quando não declara e conserva a forma anterior.</param>
public sealed record ParametrosRegraPrazoRecursoDto(
    decimal PrazoValor,
    CodigoComRotulo<UnidadePrazo> PrazoUnidade,
    bool AdmiteInstanciaSuperior,
    decimal? PrazoSegundaInstanciaValor,
    CodigoComRotulo<UnidadePrazo>? PrazoSegundaInstanciaUnidade,
    CodigoComRotulo<EfeitoSuspensivo> EfeitoSuspensivo,
    CodigoComRotulo<QuemPodeRecorrer> QuemPodeRecorrer,
    CodigoComRotulo<GuardaDaVaga> GuardaDaVaga,
    string? FormularioCodigo = null,
    CodigoComRotulo<FormaDeAberturaDoRecurso>? FormaDeAberturaDoRecurso = null);

/// <summary>Projeção de leitura de <c>RegraRecursoFase</c> (0..1) — presença = a fase admite recurso.</summary>
/// <param name="ProdutoAncoraId">
/// O <c>ProdutoDaFase</c> desta mesma fase de cujo instante de publicação o prazo de
/// interposição conta. Derivado do produto preliminar, não escrito por quem configura.
/// </param>
public sealed record RegraRecursoFaseDto(
    Guid Id,
    Guid ProdutoAncoraId,
    ReferenciaRegraDto Regra,
    ParametrosRegraPrazoRecursoDto Parametros,
    IReadOnlyList<ProcedimentoDeRecursoDto> Procedimentos);

/// <summary>Projeção de leitura da unidade que responde por uma fase — a cópia congelada ao definir o cronograma.</summary>
public sealed record UnidadeResponsavelDto(Guid OrigemId, string Sigla, string Nome);

/// <summary>Projeção de leitura de <c>FaseCronograma</c> — o eixo temporal do certame.</summary>
/// <param name="Codigo">A identidade estável da fase no processo: a etapa aponta para a fase por este código, porque o id não sobrevive à reconciliação.</param>
/// <param name="TipoFase">Os traços que a fase herda do tipo de fase.</param>
/// <param name="Cronograma">A posição da fase, o período e a unidade que responde por ela.</param>
/// <param name="Publicacoes">O que a fase publica e decide, e o recurso que admite.</param>
public sealed record FaseCronogramaDto(
    Guid Id,
    string Chave,
    string Codigo,
    TipoFaseCongeladaDto TipoFase,
    CronogramaDaFaseDto Cronograma,
    PublicacoesDaFaseDto Publicacoes,
    IReadOnlyList<BancaRequeridaDto> BancasRequeridas,
    ReferenciaTemporalDaFaseDto? ReferenciaTemporalDosDados = null)
{
    /// <summary>Chave da etapa de conferência que antecede a fase, quando declarada.</summary>
    public string? EtapaDePreAnaliseChave { get; init; }

    /// <summary>Quem assina o documento da fase, em ordem, pelo identificador da conta de cada pessoa; vazia quando a fase não tem assinantes.</summary>
    public IReadOnlyList<string> Assinantes { get; init; } = [];
}

/// <summary>Referência temporal própria da fase, com a fase citada pela identidade do tipo de fase.</summary>
public sealed record ReferenciaTemporalDaFaseDto(CodigoComRotulo<ReferenciaTipo> Tipo, DateOnly? Data, Guid? TipoFaseId);

/// <summary>Os traços que a fase herda do tipo de fase, congelados na definição do cronograma (ADR-0061).</summary>
/// <param name="OrigemId">O id do tipo de fase de que a fase foi copiada.</param>
/// <param name="OrigemData">
/// Código (<c>NO_EDITAL</c>/<c>NA_EXECUCAO</c>) e rótulo, o mesmo que o catálogo de tipos de fase publica — a origem deste campo é aquele cadastro, não a escrita daqui.
/// </param>
/// <param name="AgrupaEtapas">Se a fase agrupa etapas de avaliação.</param>
/// <param name="PermitePedidoDeReenvio">Se, nesta fase, quem analisa um documento pode pedir que a pessoa candidata o reenvie.</param>
/// <param name="ColetaInscricao">Se a fase coleta a inscrição.</param>
/// <param name="ColetaSolicitacaoIsencao">Se a fase coleta a solicitação de isenção da taxa.</param>
/// <param name="OrganizadaEmChamadas">Se a fase se repete em chamadas; o edital exige nela ao menos um formulário obrigatório.</param>
public sealed record TipoFaseCongeladaDto(
    Guid OrigemId,
    CodigoComRotulo<OrigemDataFase> OrigemData,
    bool AgrupaEtapas,
    bool PermitePedidoDeReenvio,
    bool ColetaInscricao,
    bool ColetaSolicitacaoIsencao,
    bool OrganizadaEmChamadas);

/// <summary>O que o edital decide sobre a fase: a posição, o período e quem responde.</summary>
/// <param name="Ordem">A posição da fase na sequência do cronograma.</param>
/// <param name="NoMesmoMomentoDaAnterior">Se a fase acontece no mesmo momento da fase que a antecede na lista.</param>
/// <param name="Inicio">O início do período da fase, ou nulo quando o edital não o fixa.</param>
/// <param name="Fim">O fim do período da fase, ou nulo quando o edital não o fixa.</param>
/// <param name="UnidadeResponsavel">A unidade que responde pela fase, ou nulo enquanto o rascunho ainda não a definiu.</param>
public sealed record CronogramaDaFaseDto(
    int Ordem,
    bool NoMesmoMomentoDaAnterior,
    DateTimeOffset? Inicio,
    DateTimeOffset? Fim,
    UnidadeResponsavelDto? UnidadeResponsavel);

/// <summary>O que a fase publica e decide: os produtos, o resultado, o recurso, os tipos de decisão e a regra de homologação das inscrições.</summary>
/// <param name="Produtos">Os atos que a fase publica, com o papel de cada publicação.</param>
/// <param name="ProduzResultado">
/// Derivado dos produtos declarados — a fase produz resultado quando publica ao menos um
/// produto com papel. Projetado por conveniência de quem lê; não é campo de escrita.
/// </param>
/// <param name="RegraRecurso">A regra de recurso da fase, ou nulo quando a fase não admite recurso.</param>
/// <param name="TiposDeDecisao">Os tipos de decisão que a fase declara produzir, cada um com código e rótulo, em ordem alfabética ordinal do código e sem repetição.</param>
/// <param name="RegraDeHomologacao">A regra com que a fase homologa as inscrições, ou nulo quando a fase não homologa.</param>
public sealed record PublicacoesDaFaseDto(
    IReadOnlyList<ProdutoDaFaseDto> Produtos,
    bool ProduzResultado,
    RegraRecursoFaseDto? RegraRecurso,
    IReadOnlyList<CodigoComRotulo<TipoMotivoDeDecisao>> TiposDeDecisao,
    RegraDeHomologacaoDto? RegraDeHomologacao);
