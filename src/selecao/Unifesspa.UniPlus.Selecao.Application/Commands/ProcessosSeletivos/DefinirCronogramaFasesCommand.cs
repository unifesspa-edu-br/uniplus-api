namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using System.ComponentModel;

using Domain.Enums;
using Domain.ValueObjects;

using Kernel.Domain.CodigosDeContrato;
using Kernel.Results;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.DTOs;

/// <summary>
/// Entrada de recurso de uma fase, usada por <see cref="FaseCronogramaInput"/>.
/// Presença = a fase admite recurso — sem enum, sem flag.
/// </summary>
/// <param name="AtoAncoraCodigo">
/// Tipo de ato do qual o prazo conta o instante de publicação. É resolvido <b>dentro dos
/// produtos desta mesma fase</b> (<see cref="FaseCronogramaInput.Produtos"/>) e congelado
/// como a identidade daquele produto — vincular à publicação de outra fase deixa de ser
/// exprimível, ainda que as duas declarem o mesmo tipo de ato.
/// </param>
/// <param name="PrazoValor">Valor do prazo de interposição; ausente é recusado pelo domínio.</param>
/// <param name="PrazoUnidade">Código da unidade do prazo de interposição; o domínio recusa o ausente e o desconhecido.</param>
/// <param name="AdmiteInstanciaSuperior">
/// Se o recurso desta fase admite instância superior. Obrigatório: o ausente virava <c>false</c> em silêncio, e o edital seria
/// congelado afirmando que o recurso termina na 1ª instância sem que ninguém tivesse decidido isso. Ausente ou nulo chega ao
/// domínio e é recusado (422).
/// </param>
/// <param name="PrazoSegundaInstanciaValor">Valor do prazo da 2ª instância; obrigatório com instância superior e recusado sem ela.</param>
/// <param name="PrazoSegundaInstanciaUnidade">Código da unidade do prazo da 2ª instância.</param>
/// <param name="EfeitoSuspensivo">Código do efeito suspensivo da 1ª instância; obrigatório.</param>
/// <param name="QuemPodeRecorrer">Código de quem pode recorrer; obrigatório e sem valor padrão.</param>
/// <param name="GuardaDaVaga">Código da guarda da vaga; ausente vale guardar até o resultado definitivo.</param>
/// <param name="FormularioCodigo">Código do formulário preenchido para recorrer.</param>
/// <param name="FormaDeAberturaDoRecurso">Como o recurso é aberto, entre as formas reconhecidas; ausente conserva a forma anterior.</param>
/// <param name="Procedimentos">Como o recurso de cada matéria que a fase produz é revisado.</param>
public sealed record RegraRecursoFaseInput(
    [property: ObrigatorioNoContrato]
    [property: Description("Obrigatório; ausente ou nulo é recusado (422).")]
    string? RegraCodigo,
    [property: ObrigatorioNoContrato]
    [property: Description("Obrigatório; ausente ou nulo é recusado (422).")]
    string? RegraVersao,
    [property: ObrigatorioNoContrato]
    [property: Description("Obrigatório; ausente ou nulo é recusado (422).")]
    decimal? PrazoValor,
    [property: ObrigatorioNoContrato]
    [property: Description("Obrigatório; ausente ou nulo é recusado (422).")]
    [property: AceitaCodigosDe<UnidadePrazo>] string? PrazoUnidade,
    [property: ObrigatorioNoContrato]
    [property: Description("Obrigatório; ausente ou nulo é recusado (422).")]
    string? AtoAncoraCodigo,
    [property: ObrigatorioNoContrato]
    [property: Description("Obrigatório; ausente ou nulo é recusado (422).")]
    bool? AdmiteInstanciaSuperior,
    [property: ObrigatorioNoContrato]
    [property: Description("Obrigatório; ausente ou nulo é recusado (422).")]
    [property: AceitaCodigosDe<EfeitoSuspensivo>] string? EfeitoSuspensivo,
    [property: ObrigatorioNoContrato]
    [property: Description("Obrigatório; ausente ou nulo é recusado (422).")]
    [property: AceitaCodigosDe<QuemPodeRecorrer>] string? QuemPodeRecorrer,
    decimal? PrazoSegundaInstanciaValor = null,
    [property: AceitaCodigosDe<UnidadePrazo>] string? PrazoSegundaInstanciaUnidade = null,
    [property: AceitaCodigosDe<GuardaDaVaga>] string? GuardaDaVaga = null,
    [property: Description("Código do formulário do processo que o candidato preenche para recorrer. Na substituição integral, omitir apaga o formulário já indicado; a publicação recusa recurso sem formulário.")] string? FormularioCodigo = null,
    IReadOnlyList<ProcedimentoDeRecursoInput>? Procedimentos = null,
    [property: Description("Como o recurso é aberto: RESULTADO_PRELIMINAR_CONSOLIDADO ou RESULTADO_POR_BANCA. Na substituição integral, omitir retira a declaração e o recurso volta à forma anterior; o código desconhecido é recusado (422).")]
    [property: AceitaCodigosDe<FormaDeAberturaDoRecurso>] string? FormaDeAberturaDoRecurso = null);

/// <summary>
/// Entrada de um produto publicado pela fase, usada por <see cref="FaseCronogramaInput"/>.
/// </summary>
/// <param name="AtoCodigo">Código do tipo de ato no catálogo de Publicações.</param>
/// <param name="Papel">
/// <c>PRELIMINAR</c>, <c>DEFINITIVO</c> ou ausente. Ausente é o caso do ato que não é
/// resultado: a fase publica um aviso sem que isso a torne produtora de resultado. O papel
/// só é aceito em tipo de ato que o catálogo declara resultado — o handler resolve.
/// </param>
public sealed record ProdutoDaFaseInput(
    [property: ObrigatorioNoContrato]
    [property: Description("Obrigatório; ausente ou nulo é recusado (422).")]
    string? AtoCodigo,
    [property: AceitaCodigosDe<PapelDaPublicacaoPrevista>] string? Papel = null,
    [property: Description("Chave local da banca responsável. Na substituição integral, omitir retira a declaração.")] string? BancaResponsavelChave = null,
    [property: Description("Chaves locais das bancas que publicam, na ordem em que a lista é mostrada; cada banca só uma vez. Omitir a lista e enviar lista vazia valem o mesmo; na substituição integral, omitir retira a lista já declarada.")] string[]? BancasQuePublicamChaves = null);

/// <summary>
/// Entrada de uma banca requerida pela fase, usada por <see cref="FaseCronogramaInput"/>.
/// </summary>
/// <param name="TipoBancaId">
/// Id do <c>TipoBanca</c> vivo no cadastro de Configuração. O handler o resolve e congela
/// o par identidade-e-código por valor (cópia congelada, ADR-0061).
/// </param>
/// <param name="CategoriasDocumentoIds">
/// Os candidatos atendidos: as categorias de documento que esta banca julga, referenciadas
/// pelo id do cadastro e congeladas por valor como o tipo de banca. Vazio é declarável
/// quando o tipo já identifica a banca sozinho dentro da fase.
/// </param>
/// <param name="RegraDeDeliberacao">
/// Como a banca é composta e delibera. Opcional no rascunho; a publicação e a retificação a exigem.
/// </param>
/// <param name="Id">
/// O id da banca que a leitura devolveu. Com ele, a banca é a mesma e mantém a identidade ao mudar de tipo, de regra ou de
/// posição; sem ele, ou com id que não é de banca da fase, a banca é criada de novo.
/// </param>
public sealed record BancaRequeridaInput(
    Guid TipoBancaId,
    IReadOnlyList<Guid> CategoriasDocumentoIds,
    RegraDeDeliberacaoInput? RegraDeDeliberacao = null,
    Guid? Id = null, [property: AceitaCodigosDe<ConsequenciaDoDescumprimento>] string? ConsequenciaDaAusencia = null,
    decimal? LimiteDeCadastrosPorAvaliador = null, [property: AceitaCodigosDe<FormaDeAtribuicaoAosAvaliadores>] string? FormaDeAtribuicaoAosAvaliadores = null,
    SessaoDaBancaInput? FormaDaSessao = null, DeclaracaoDeParticipacaoInput? DeclaracaoDeParticipacao = null)
{
    /// <summary>
    /// Códigos das modalidades da convocação que a banca atende. Obrigatória; ausente, nula ou vazia é recusada (422).
    /// </summary>
    [ObrigatorioNoContrato, Description("Códigos das modalidades da convocação que a banca atende. Obrigatória; ausente, nula ou lista vazia é recusada (422).")]
    public IReadOnlyList<string>? ModalidadesDaConvocacao { get; init; }

    /// <summary>Declara se quem avaliou fica impedido de julgar o recurso; a omissão retira a declaração.</summary>
    [Description("Declara se quem avaliou fica impedido de julgar o recurso. true e false são declarações do autor; omitir retira a declaração. Só true impede.")]
    public bool? ImpedeQuemAvaliouDeJulgarORecurso { get; init; }

    /// <summary>Quem recebe o recurso quando uma só pessoa decide; ausente significa não declarado.</summary>
    [AceitaCodigosDe<CriterioDeAtribuicaoDoRecurso>, Description("Quem recebe o recurso quando uma só pessoa decide; ausente significa não declarado.")]
    public string? CriterioDeAtribuicaoDoRecurso { get; init; }

    /// <summary>Se a presidência pode redesignar análise já atribuída; ausente significa não declarado.</summary>
    [Description("Se a presidência pode redesignar análise já atribuída. Designar análise livre é sempre permitido; ausente significa não declarado.")]
    public bool? PresidenciaPodeRedesignarAnalise { get; init; }

    /// <summary>Se a presidência pode redesignar recurso já atribuído; ausente significa não declarado.</summary>
    [Description("Se a presidência pode redesignar recurso já atribuído. Designar recurso livre é sempre permitido; ausente significa não declarado.")]
    public bool? PresidenciaPodeRedesignarRecurso { get; init; }

    /// <summary>Quem julga o recurso contra a decisão desta banca; ausente significa não declarado.</summary>
    [AceitaCodigosDe<BancaQueJulgaORecurso>, Description("Quem julga o recurso contra a decisão desta banca; ausente significa não declarado.")]
    public string? BancaQueJulgaORecurso { get; init; }

    /// <summary>Os itens que a banca de conferência verifica, na ordem. Na substituição integral, omitir a lista a retira.</summary>
    [Description("Itens de conferência da banca, na ordem. Omitir retira os itens; cada item tem chave única na banca e texto de até 500 caracteres.")]
    public IReadOnlyList<ItemDeConferenciaInput>? ItensDeConferencia { get; init; }
}

/// <summary>
/// Entrada de uma fase do cronograma, usada por
/// <see cref="DefinirCronogramaFasesCommand"/>. O handler resolve
/// <see cref="TipoFaseId"/> e <see cref="BancasRequeridas"/> contra o módulo
/// Configuração e congela os atributos vigentes por valor (cópia congelada,
/// ADR-0061) — o cliente não os declara diretamente.
/// </summary>
/// <param name="Produtos">Tudo o que a fase publica, com o papel de cada publicação.</param>
/// <param name="UnidadeResponsavelId">
/// Id da unidade da Unifesspa que responde pela fase. Opcional no rascunho; a publicação e
/// a retificação a exigem. O handler a resolve pela porta <c>IResolvedorDaUnidadeResponsavel</c> e congela id, sigla
/// e nome por valor (cópia congelada, ADR-0061).
/// </param>
/// <param name="TiposDeDecisao">
/// Os tipos de decisão que a fase declara produzir, como o cliente os escreveu. Ausente ou vazio: nenhum. A
/// ordem não importa, e a leitura os devolve em ordem canônica. Tirar um tipo mantém os motivos escolhidos daquele tipo: o
/// congelamento da versão recusa até que sejam retirados ou o tipo volte a ser declarado.
/// </param>
/// <param name="RegraDeHomologacao">
/// A regra com que a fase homologa as inscrições. O efeito da gravação sobre ela está na descrição do campo no contrato.
/// </param>
public sealed record FaseCronogramaInput(
    [property: Description("Posição da fase no cronograma, na ordem em que as fases acontecem.")]
    int Ordem,
    [property: Description("Identificador da fase no cadastro de fases da Configuração. O sistema copia os dados vigentes da fase, e o cliente não os declara.")]
    Guid TipoFaseId,
    [property: Description("Tudo o que a fase publica, com o papel de cada publicação.")]
    IReadOnlyList<ProdutoDaFaseInput> Produtos,
    [property: Description("As bancas que a fase exige.")]
    IReadOnlyList<BancaRequeridaInput> BancasRequeridas,
    [property: Description("Início do período da fase.")]
    DateTimeOffset? Inicio = null,
    [property: Description("Fim do período da fase.")]
    DateTimeOffset? Fim = null,
    [property: Description("Como o recurso da fase funciona: instâncias, prazos, efeito suspensivo, guarda da vaga e procedimentos.")]
    RegraRecursoFaseInput? RegraRecurso = null,
    [property: Description("Identificador da unidade da Unifesspa que responde pela fase. Opcional no rascunho; a publicação e a retificação o exigem.")]
    Guid? UnidadeResponsavelId = null,
    [property: AceitaCodigosDe<TipoMotivoDeDecisao>]
    [property: Description("Os tipos de decisão que a fase declara produzir. Ausente ou vazio: nenhum. A ordem não importa, e a leitura os devolve em ordem canônica. Tirar um tipo mantém os motivos escolhidos daquele tipo, e o congelamento da versão recusa até que sejam retirados ou o tipo volte a ser declarado.")]
    IReadOnlyList<string?>? TiposDeDecisao = null,
    [property: Description("Como a fase homologa as inscrições. A gravação substitui a fase inteira: se este campo vier ausente ou nulo, a fase deixa de homologar e a regra que ela tinha é apagada. Quem grava devolve a regra lida na consulta, mesmo quando não a altera.")]
    RegraDeHomologacaoInput? RegraDeHomologacao = null)
{
    /// <summary>
    /// A fase acontece no mesmo momento da fase de ordem imediatamente anterior, e não depois dela. Vale a partir da segunda fase. É
    /// substituição integral e obrigatória: ausente ou nulo é recusado, e falso informado é aceito.
    /// </summary>
    [ObrigatorioNoContrato]
    [Description("A fase acontece no mesmo momento da fase de ordem imediatamente anterior, e não depois dela. Vale a partir da segunda fase. A gravação substitui a fase inteira. Obrigatório; ausente ou nulo é recusado (422), e falso informado é aceito.")]
    public bool? NoMesmoMomentoDaAnterior { get; init; }

    /// <summary>Referência temporal própria; ausente apaga a referência. Devolva a referência lida na consulta.</summary>
    [Description("Referência temporal própria da fase. Ausente ou nula apaga a referência; devolva a referência lida na consulta.")]
    public ReferenciaTemporalDaFaseInput? ReferenciaTemporalDosDados { get; init; }

    /// <summary>Chave da etapa de conferência; omitir retira a declaração.</summary>
    [Description("Chave da etapa de conferência que antecede esta fase. Na substituição integral, omitir retira a declaração.")]
    public string? EtapaDePreAnaliseChave { get; init; }

    /// <summary>
    /// Quem assina o documento da fase, em ordem, pelo identificador da conta de cada pessoa. É substituição integral: a ordem
    /// enviada é a gravada, e ausente, nulo ou lista vazia retiram os assinantes da fase.
    /// </summary>
    [Description("Pessoas que assinam o documento da fase, em ordem, cada uma pelo identificador da conta dela no Uni+ (sem nome, CPF nem e-mail). A gravação substitui a fase inteira: devolva a lista lida na consulta para mantê-la; ausente, nulo ou lista vazia retiram os assinantes da fase. Pessoa que ainda não confirmou que aceita ser assinante ou não está no cadastro de assinantes é recusada (422) no campo fases[n].assinantes[m].")]
    public IReadOnlyList<string>? Assinantes { get; init; }
}

/// <summary>Referência temporal da fase, com a fase citada pela identidade do tipo de fase.</summary>
public sealed record ReferenciaTemporalDaFaseInput(string? Tipo, DateOnly? Data, Guid? TipoFaseId);

/// <summary>
/// Substitui integralmente o cronograma de fases do processo (CA-06):
/// o handler resolve, via <c>ITipoFaseReader</c>/<c>ITipoBancaReader</c>/
/// <c>ICategoriaDocumentoReader</c>/<c>IPrecedenciaFaseReader</c> (módulo Configuração,
/// ADR-0056) e
/// <c>ITipoAtoPublicadoReader</c> (módulo Publicações), os snapshots-copy e o grafo
/// de precedências, e delega a montagem/validação ao domínio.
/// </summary>
public sealed record DefinirCronogramaFasesCommand(
    Guid ProcessoSeletivoId,
    IReadOnlyList<FaseCronogramaInput> Fases) : ICommand<Result>;
