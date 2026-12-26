namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using System.ComponentModel;

using Domain.Enums;
using Domain.ValueObjects;

using Kernel.Domain.CodigosDeContrato;
using Kernel.Results;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.DTOs;

/// <summary>
/// Item de entrada de uma etapa pontuada, usado por
/// <see cref="DefinirEtapasCommand"/>. <see cref="Id"/> é opcional: quando
/// informado e corresponder a uma etapa já existente no processo, o handler
/// atualiza a MESMA etapa em vez de recriá-la — preservando a identidade que
/// critérios de desempate ou regras de eliminação da classificação possam
/// referenciar (<c>etapa_ref</c>). Omitido (ou sem correspondência), o
/// handler cria uma etapa nova.
/// </summary>
/// <param name="TiposDeDecisao">
/// Os tipos de decisão que a etapa declara produzir, como o cliente os escreveu. Ausente ou vazio: nenhum; a
/// gravação substitui a declaração anterior. A ordem não importa, e a leitura os devolve em ordem canônica. Tirar um tipo
/// mantém os motivos escolhidos daquele tipo: o congelamento da versão recusa até que sejam retirados ou o tipo volte a ser
/// declarado.
/// </param>
/// <param name="RegraDeDivisaoDeVotos">
/// Como a etapa resolve a divisão de votos; hoje só <c>RESULTADO_FAVORAVEL_A_PESSOA_CANDIDATA</c>. Na substituição integral, omitir
/// retira a declaração e a etapa volta ao comportamento anterior; o código desconhecido é recusado (422).
/// </param>
/// <param name="TipoEtapaOrigemId">
/// Id do tipo de etapa ativo em Configuração. Obrigatório em toda
/// definição — o handler resolve o item via <c>ITipoEtapaReader</c> e congela um
/// cópia congelada independente do rótulo editorial (<paramref name="Nome"/>).
/// </param>
/// <remarks>
/// <para>
/// <c>Produtos</c>, <c>Bancas</c> e <c>Recursos</c> são obrigatórios no contrato: a gravação substitui a coleção inteira, e uma
/// chave ausente era indistinguível de "a etapa não tem nenhum". Um cliente que não conhecesse os campos — uma tela anterior,
/// um script de importação, uma chamada montada a partir de exemplo antigo — apagava em silêncio os produtos, as bancas e os
/// recursos de todas as etapas do processo.
/// </para>
/// <para>
/// A chave omitida e a chave presente com <c>null</c> chegam ao comando como nulo, e a regra <c>NotNull</c> do validador as
/// recusa com 422 e o campo nomeado. A lista vazia continua sendo o que deve ser: a declaração explícita de que não há nenhum.
/// É a mesma razão pela qual <c>BaseadoEmEnem</c> e <c>Cobra</c> são obrigatórios nos seus comandos — o silêncio não pode
/// significar uma escolha que o operador não fez.
/// </para>
/// <para>
/// O <c>= null!</c> existe só para o compilador: <c>Id</c>, <c>FaseCodigo</c>, <c>Inicio</c> e <c>Fim</c>
/// já têm valor padrão (nulo), e parâmetro sem default não pode vir depois de um que tem. O tipo das
/// três coleções é não anulável porque o validador as recusa antes de o handler rodar. Quem construir o record em código —
/// teste, ambiente de teste, qualquer chamador futuro — precisa declará-las explicitamente; nenhum diagnóstico avisa se
/// esquecer, e o handler desreferencia.
/// </para>
/// <para>
/// <c>NotaMaxima</c> e <c>PassoDoLancamento</c> são opcionais e, de propósito, sem
/// <c>[JsonRequired]</c>. Como a gravação substitui a etapa, um cliente que omite os campos
/// apaga a escala em silêncio; isso é aceito até a tela do editor passar a enviá-los. Para a
/// nota máxima a perda aparece no conferência da publicação, que a exige da etapa com nota; para o
/// passo não aparece em lugar nenhum, porque ele nunca é obrigatório. Ficam no fim da lista
/// posicional para não deslocar quem constrói o record por posição.
/// </para>
/// <para>
/// <c>FormaDeAvaliacao</c> (<c>OBJETIVA</c> ou <c>HUMANA</c>) e a regra de consolidação seguem a
/// mesma política dos dois campos anteriores: omitidos, são apagados, e a falta só é cobrada na
/// publicação. A regra é declarada por código e versão do catálogo; o hash nunca vem do
/// corpo da requisição.
/// </para>
/// <para>
/// <c>ItensDeAvaliacao</c> e <c>EscalaDeAtendimento</c> seguem a mesma política: omitidos, são
/// apagados, e a lista vazia vale por ausência. O item com <c>Id</c> de um item existente da
/// etapa atualiza a mesma linha, preservando a identidade para quem aponta para ela; sem id é
/// item novo.
/// </para>
/// <para>
/// Devolva o <c>id</c> de cada etapa que continua. A etapa omitida, ou devolvida sem <c>id</c>, sai do processo e leva
/// junto os motivos de decisão escolhidos nela que ainda não constam de edital publicado.
/// </para>
/// </remarks>
public sealed record EtapaProcessoInput(
    [property: ObrigatorioNoContrato, Description("Obrigatório; ausente ou nulo é recusado (422).")] string? Nome,
    [property: ObrigatorioNoContrato, Description("Obrigatório; ausente ou nulo é recusado (422).")][property: AceitaCodigosDe<CaraterEtapa>] string? Carater,
    Guid TipoEtapaOrigemId,
    [property: ObrigatorioNoContrato, Description("Obrigatório; ausente ou nulo é recusado (422).")] int? Ordem,
    [property: ObrigatorioNoContrato, Description("Obrigatória; ausente, nula ou lista vazia é recusada (422).")] IReadOnlyList<IReadOnlyList<CondicaoPrecondicaoInput>>? CondicaoDoPublico,
    decimal? Peso = null,
    decimal? NotaMinima = null,
    Guid? Id = null,
    string? FaseCodigo = null,
    [property: ObrigatorioNoContrato, Description("Obrigatório; ausente ou nulo é recusado (422).")] IReadOnlyList<ProdutoDaEtapaInput> Produtos = null!,
    DateTimeOffset? Inicio = null,
    DateTimeOffset? Fim = null,
    [property: ObrigatorioNoContrato, Description("Obrigatório; ausente ou nulo é recusado (422).")] IReadOnlyList<BancaDaEtapaInput> Bancas = null!,
    [property: ObrigatorioNoContrato, Description("Obrigatório; ausente ou nulo é recusado (422).")] IReadOnlyList<RecursoDaEtapaInput> Recursos = null!,
    decimal? NotaMaxima = null,
    decimal? PassoDoLancamento = null,
    [property: AceitaCodigosDe<FormaDeAvaliacao>] string? FormaDeAvaliacao = null,
    string? RegraConsolidacaoCodigo = null,
    string? RegraConsolidacaoVersao = null,
    IReadOnlyList<ItemDeAvaliacaoInput>? ItensDeAvaliacao = null,
    IReadOnlyList<NivelDeAtendimentoInput>? EscalaDeAtendimento = null,
    [property: AceitaCodigosDe<TipoMotivoDeDecisao>] IReadOnlyList<string?>? TiposDeDecisao = null,
    [property: AceitaCodigosDe<RegraDeDivisaoDeVotos>] string? RegraDeDivisaoDeVotos = null,
    [property: Description("Chave local da fase que produz os dados conferidos; só na etapa de conferência e exclusiva com etapaProdutoraChave. Na substituição integral, omitir retira a declaração.")] string? FaseProdutoraChave = null,
    [property: Description("Chave local da etapa que produz os dados conferidos; só na etapa de conferência e exclusiva com faseProdutoraChave. Na substituição integral, omitir retira a declaração.")] string? EtapaProdutoraChave = null,
    [property: Description("Chave local da etapa de conferência que antecede esta etapa de análise documental. Na substituição integral, omitir retira a declaração.")] string? EtapaDePreAnaliseChave = null,
    [property: Description("Id da unidade que cuida das bancas da etapa, no cadastro de unidades. Opcional; a unidade inexistente é recusada (422). Na substituição integral, omitir retira a declaração.")] Guid? UnidadeDasBancasId = null);

/// <summary>Um item de avaliação (critério ou bloco) da etapa e a pontuação máxima que ele vale.</summary>
public sealed record ItemDeAvaliacaoInput([property: ObrigatorioNoContrato, Description("Obrigatório; ausente ou nulo é recusado (422).")] string? Rotulo, decimal PontuacaoMaxima, Guid? Id = null);

/// <summary>Um nível da escala de atendimento: o rótulo e a fração da pontuação do item que ele vale.</summary>
/// <param name="Fracao">Fração da pontuação do item que o nível vale, de 0 a 1; ausente é recusada pelo domínio.</param>
/// <param name="Chave">Informe a chave do nível que permanece.</param>
public sealed record NivelDeAtendimentoInput([property: ObrigatorioNoContrato, Description("Obrigatório; ausente ou nulo é recusado (422).")] string? Rotulo, [property: ObrigatorioNoContrato, Description("Obrigatório; ausente ou nulo é recusado (422).")] decimal? Fracao, string? Chave = null);

/// <summary>Uma banca requerida pela etapa — o id do tipo no cadastro de Configuração.</summary>
/// <param name="TipoBancaId">Id do tipo de banca vivo no cadastro de Configuração.</param>
/// <param name="RegraDeDeliberacao">
/// Como a banca é composta e delibera. Opcional no rascunho; a publicação e a retificação a exigem.
/// </param>
/// <param name="Id">
/// O id da banca que a leitura devolveu. Com ele, a banca é a mesma e mantém a identidade ao mudar de tipo, de regra ou de
/// posição; sem ele, ou com id que não é de banca da etapa, a banca é criada de novo.
/// </param>
public sealed record BancaDaEtapaInput(Guid TipoBancaId, RegraDeDeliberacaoInput? RegraDeDeliberacao = null, Guid? Id = null, [property: AceitaCodigosDe<ConsequenciaDoDescumprimento>] string? ConsequenciaDaAusencia = null,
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
/// Um recurso da etapa. <paramref name="AtoAncoraCodigo"/> é o tipo de ato do resultado
/// preliminar da própria etapa de cuja divulgação o prazo corre: é por ele que Application
/// resolve, dentro dos produtos preliminares da etapa, qual publicação inicia o prazo. <paramref name="AdmiteInstanciaSuperior"/> é
/// obrigatório pela mesma razão das listas da etapa: o ausente virava <c>false</c> em silêncio, e o recurso seria guardado
/// sem instância superior sem que ninguém o tivesse decidido. Ausente ou nulo chega ao domínio e é recusado (422).
/// <paramref name="Procedimentos"/> declara como o recurso de cada matéria que a etapa produz é revisado.
/// </summary>
/// <param name="PrazoValor">Valor do prazo de interposição; ausente é recusado pelo domínio.</param>
/// <param name="PrazoUnidade">Código da unidade do prazo de interposição; o domínio recusa o ausente e o desconhecido.</param>
/// <param name="PrazoSegundaInstanciaValor">Valor do prazo da 2ª instância; obrigatório com instância superior e recusado sem ela.</param>
/// <param name="PrazoSegundaInstanciaUnidade">Código da unidade do prazo da 2ª instância.</param>
/// <param name="EfeitoSuspensivo">Código do efeito suspensivo da 1ª instância; obrigatório.</param>
/// <param name="QuemPodeRecorrer">Código de quem pode recorrer; obrigatório e sem valor padrão.</param>
/// <param name="GuardaDaVaga">Código da guarda da vaga; ausente vale guardar até o resultado definitivo.</param>
/// <param name="FormularioCodigo">Código do formulário preenchido para recorrer.</param>
/// <param name="FormaDeAberturaDoRecurso">Como o recurso é aberto, entre as formas reconhecidas; ausente conserva a forma anterior.</param>
public sealed record RecursoDaEtapaInput(
    [property: ObrigatorioNoContrato, Description("Obrigatório; ausente ou nulo é recusado (422).")] string? RegraCodigo,
    [property: ObrigatorioNoContrato, Description("Obrigatório; ausente ou nulo é recusado (422).")] string? RegraVersao,
    [property: ObrigatorioNoContrato, Description("Obrigatório; ausente ou nulo é recusado (422).")] decimal? PrazoValor,
    [property: ObrigatorioNoContrato, Description("Obrigatório; ausente ou nulo é recusado (422).")][property: AceitaCodigosDe<UnidadePrazo>] string? PrazoUnidade,
    [property: ObrigatorioNoContrato, Description("Obrigatório; ausente ou nulo é recusado (422).")] bool? AdmiteInstanciaSuperior,
    [property: ObrigatorioNoContrato, Description("Obrigatório; ausente ou nulo é recusado (422).")][property: AceitaCodigosDe<EfeitoSuspensivo>] string? EfeitoSuspensivo,
    [property: ObrigatorioNoContrato, Description("Obrigatório; ausente ou nulo é recusado (422).")] string? AtoAncoraCodigo,
    [property: ObrigatorioNoContrato, Description("Obrigatório; ausente ou nulo é recusado (422).")][property: AceitaCodigosDe<QuemPodeRecorrer>] string? QuemPodeRecorrer,
    decimal? PrazoSegundaInstanciaValor = null,
    [property: AceitaCodigosDe<UnidadePrazo>] string? PrazoSegundaInstanciaUnidade = null,
    [property: AceitaCodigosDe<GuardaDaVaga>] string? GuardaDaVaga = null,
    [property: Description("Código do formulário do processo que o candidato preenche para recorrer. Na substituição integral, omitir apaga o formulário já indicado; a publicação recusa recurso sem formulário.")] string? FormularioCodigo = null,
    IReadOnlyList<ProcedimentoDeRecursoInput>? Procedimentos = null,
    [property: Description("Como o recurso é aberto: RESULTADO_PRELIMINAR_CONSOLIDADO ou RESULTADO_POR_BANCA. Na substituição integral, omitir retira a declaração e o recurso volta à forma anterior; o código desconhecido é recusado (422).")]
    [property: AceitaCodigosDe<FormaDeAberturaDoRecurso>] string? FormaDeAberturaDoRecurso = null);

/// <summary>O que uma etapa publica: o código do tipo de ato e o papel no ciclo recursal.</summary>
/// <param name="Papel">Código de <see cref="PapelDaPublicacaoPrevista"/>, como o produto da fase o recebe.</param>
public sealed record ProdutoDaEtapaInput([property: ObrigatorioNoContrato, Description("Obrigatório; ausente ou nulo é recusado (422).")] string? AtoCodigo, [property: AceitaCodigosDe<PapelDaPublicacaoPrevista>] string? Papel = null, [property: Description("Chave local da banca responsável. Na substituição integral, omitir retira a declaração.")] string? BancaResponsavelChave = null, [property: Description("Chaves locais das bancas que publicam, na ordem em que a lista é mostrada; cada banca só uma vez. Omitir a lista e enviar lista vazia valem o mesmo; na substituição integral, omitir retira a lista já declarada.")] string[]? BancasQuePublicamChaves = null);

/// <summary>
/// Substitui integralmente as etapas pontuadas do processo (CA-02).
/// Etapas de caráter classificatória/ambas com peso compõem o divisor
/// da média.
/// </summary>
public sealed record DefinirEtapasCommand(
    Guid ProcessoSeletivoId,
    IReadOnlyList<EtapaProcessoInput> Etapas) : ICommand<Result>;
