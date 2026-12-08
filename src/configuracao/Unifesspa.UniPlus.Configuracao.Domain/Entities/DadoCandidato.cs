namespace Unifesspa.UniPlus.Configuracao.Domain.Entities;

using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Services;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Domain.Entities;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;

using static Unifesspa.UniPlus.Configuracao.Domain.Entities.ConferenciaDaDefinicaoDoDado;

/// <summary>
/// Um dado do candidato no catálogo <c>dados_do_candidato</c> (UNI-REQ-0143, ADR-0136):
/// o que o sistema sabe perguntar ou derivar sobre um candidato. Para cada dado, o seu
/// <see cref="Dominio"/>, a sua <see cref="Origem"/>, a sua <see cref="Cardinalidade"/>, a
/// <see cref="FonteValores"/> do categórico, o <see cref="PontoResolucao"/>, o
/// <see cref="Binding"/>, o <see cref="Escopo"/> e a proteção de dados que o tratamento exige.
/// Não armazena o valor de nenhum candidato.
/// </summary>
/// <remarks>
/// <para>
/// Dois regimes no mesmo cadastro: o dado de <b>sistema</b> é semeado por código e só tem editáveis o
/// nome, a descrição, o componente de exibição e a proteção de dados — a definição, que o sistema calcula ou lê, é travada —; o
/// dado do <b>administrador</b> é cadastrado em tempo de execução. Nos dois regimes, criar o dado ou
/// mudar a proteção o deixa pendente de aprovação da proteção de dados (ADR-0153). Em nenhum dos dois o dado é apagado: desativar bloqueia só
/// vínculos novos, e o processo que já o usa continua com a cópia que congelou (ADR-0061).
/// </para>
/// </remarks>
public sealed class DadoCandidato : EntityBase, IAuditableEntity
{
    /// <summary>
    /// O nome social preferido pelo titular. Na consulta administrativa é dado pessoal, como todo texto;
    /// o que é público é a forma de identificação nos pontos de publicação, que não passa pela
    /// classificação do dado (ADR-0082).
    /// </summary>
    public const string CodigoDoNomeSocial = "NOME_SOCIAL";

    public static IReadOnlyList<FieldError> RecusasDoDescritivo(string nome, string? descricao, CodigoInformado<ComponenteDeExibicao> componente) =>
        ValidarDescritivo(nome, descricao, componente).Errors;

    public static IReadOnlyList<FieldError> RecusasDaDefinicaoQueNaoDependemDoDado(DefinicaoDoDado definicao)
    {
        ArgumentNullException.ThrowIfNull(definicao);
        return [.. ForaDoVocabulario(definicao), .. ValidarProtecao(null, definicao.ClassificacaoProtecao, definicao.FinalidadeTratamento, definicao.HipoteseLegal).Errors];
    }

    public static IReadOnlyList<FieldError> RecusasDaCorrecaoDeValorQueNaoDependemDoDado(string? descricao, string? orientacao) =>
        ConferenciaDosValoresDoDado.ConferirTextos(null, descricao, orientacao).Errors;

    public string Codigo { get; private set; } = null!;
    public string Nome { get; private set; } = null!;
    /// <summary>
    /// O que o dado significa, para quem analisa a inscrição: obrigatória, e congelada pela publicação no
    /// dado coletado e no derivado do processo.
    /// </summary>
    public string Descricao { get; private set; } = null!;

    /// <summary>
    /// Como a tela exibe o valor quando o modo de exibição não se deduz do tipo, do formato nem da
    /// classificação; <see langword="null"/> deixa o padrão que a consulta resolve. Apresentação do dado:
    /// mudá-lo não altera a proteção de dados nem reinicia o dado aprovado.
    /// </summary>
    public ComponenteDeExibicao? ComponenteExibicao { get; private set; }
    public TipoDoDado Dominio { get; private set; }
    public OrigemDado Origem { get; private set; }
    public QuantidadeDeValores Cardinalidade { get; private set; }

    /// <summary>
    /// De onde vêm os valores de um dado categórico (ADR-0136) — <see langword="null"/> para
    /// booleano e numérico. Quem consome o dado decide por ela, nunca pelo código do dado.
    /// </summary>
    public FonteValoresDado? FonteValores { get; private set; }

    /// <summary>
    /// Código canônico da fase (<see cref="TipoFaseCatalogo"/>) em que o valor
    /// deste dado fica conhecido (ADR-0116). Não é FK — é referência por valor,
    /// como <see cref="Codigo"/> de <c>Modalidade</c>.
    /// </summary>
    public string PontoResolucao { get; private set; } = null!;

    /// <summary>
    /// Referência de onde/como o valor do dado é produzido (ADR-0116), no formato
    /// <c>"{PREFIXO}:{REFERENCIA}"</c> com prefixo coerente com <see cref="Origem"/>.
    /// </summary>
    public string Binding { get; private set; } = null!;

    /// <summary>O formato do texto — só no dado de domínio texto.</summary>
    public FormatoTexto? Formato { get; private set; }

    /// <summary>Sobre quem o dado é respondido: o candidato ou cada membro de um grupo repetível.</summary>
    public EscopoDado Escopo { get; private set; }

    /// <summary>Classificação de proteção de dados na escala da ADR-0081.</summary>
    public ClassificacaoDeProtecao ClassificacaoProtecao { get; private set; }

    /// <summary>Para que o dado é tratado.</summary>
    public string FinalidadeTratamento { get; private set; } = null!;

    /// <summary>Hipótese legal de tratamento, do art. 7º ou do art. 11 da LGPD conforme a classificação.</summary>
    public HipoteseLegalTratamento HipoteseLegal { get; private set; }

    /// <summary>
    /// Dado semeado pelo sistema: o nome, a descrição e o componente de exibição são editáveis
    /// (<see cref="AlterarDescritivo"/>), e a proteção de dados, por <see cref="AlterarDefinicao"/>; a
    /// definição que o sistema calcula ou lê é travada.
    /// </summary>
    public bool SemeadoPeloSistema { get; private set; }

    /// <summary>
    /// O circuito de aprovação da proteção de dados (ADR-0153): o dado só entra na configuração e na
    /// publicação de processo seletivo depois de aprovado, e criar ou mudar a proteção o deixa pendente.
    /// </summary>
    public AprovacaoDaProtecao Aprovacao { get; private set; } = new();

    /// <summary>Dado inativo não recebe vínculo novo; os existentes continuam.</summary>
    public bool Ativo { get; private set; }

    /// <summary>
    /// As regras padrão do derivado por regra do administrador (ADR-0136): <c>{quando, contribui}</c>,
    /// sem ordem, avaliadas por união. São o ponto de partida que o processo copia; a cópia do
    /// processo é a que vale.
    /// </summary>
    public IReadOnlyList<RegraDerivacao> RegrasPadrao { get; private set; } = [];

    /// <summary>
    /// O dado de membro que o agregado aponta (ADR-0138), ou <see langword="null"/> quando o dado não
    /// é agregado sobre grupo repetível.
    /// </summary>
    public string? DadoDeMembroAgregado => VinculoDeDado.Nomeado(Binding, MecanismoDoVinculo.ResumoDeGrupo);

    /// <summary>O valor do dado vem da regra de derivação do próprio dado.</summary>
    public bool DerivadoPorRegra =>
        VinculoDeDado.Usa(Binding, MecanismoDoVinculo.RegraDeDerivacao);

    public string? CreatedBy { get; private set; }
    public string? UpdatedBy { get; private set; }

    private readonly List<DadoValorDominio> _valoresDominioDeclarados = [];

    /// <summary>
    /// Os valores de um categórico de fonte global, com a descrição que orienta a escolha do
    /// candidato quando <see cref="Origem"/> é <see cref="OrigemDado.Declarado"/> (ADR-0116).
    /// Não ordenada aqui (mesmo padrão de <c>AtendimentoEspecializado.Condicoes</c>)
    /// — a ordenação por <c>Ordem</c>/<c>Codigo</c> é responsabilidade de quem
    /// projeta a leitura (<c>DadoCandidatoReader</c>), não do agregado.
    /// </summary>
    public IReadOnlyCollection<DadoValorDominio> ValoresDominioDeclarados => _valoresDominioDeclarados.AsReadOnly();

    // Construtor de materialização do EF Core.
    private DadoCandidato()
    {
    }

    internal DadoCandidato(DescritivoDoDado descritivo, OrigemDado origem, string binding, EixosDaDefinicao eixos, bool sistema)
    {
        Codigo = descritivo.Codigo;
        Nome = descritivo.Nome;
        Descricao = descritivo.Descricao ?? string.Empty;
        ComponenteExibicao = descritivo.ComponenteExibicao.Valor;
        Origem = origem;
        Binding = binding;
        AplicarEixos(eixos);
        SemeadoPeloSistema = sistema;
        Ativo = true;
    }

    /// <summary>
    /// Substitui as regras padrão do derivado por regra do administrador, conferidas contra o
    /// catálogo (<see cref="ValidadorRegrasPadrao"/>). Lista vazia remove as regras.
    /// </summary>
    public Result DefinirRegrasPadrao(IReadOnlyList<RegraDerivacao> regras, CatalogoDeDados catalogo)
    {
        ArgumentNullException.ThrowIfNull(regras);
        ArgumentNullException.ThrowIfNull(catalogo);

        Result validacao = ConferirRegrasPadrao(RegraPadraoLida.DasGravadas(regras), catalogo);
        if (validacao.IsFailure)
        {
            return validacao;
        }

        RegrasPadrao = [.. regras];
        Aprovacao.AoEditarItem(protecaoMudou: false);
        return Result.Success();
    }

    /// <summary>Confere as regras sem alterar o dado.</summary>
    public Result ConferirRegrasPadrao(IReadOnlyList<RegraPadraoLida> regras, CatalogoDeDados catalogo)
    {
        ArgumentNullException.ThrowIfNull(regras);
        ArgumentNullException.ThrowIfNull(catalogo);
        return ConferenciaDasRegrasPadraoDoDado.Conferir(this, regras, catalogo);
    }

    /// <summary>
    /// Desativa um valor do dado do administrador: condição nova que o cite é recusada, e a que já o
    /// citava continua. O valor do dado de sistema só muda por nova versão do sistema.
    /// </summary>
    public Result DesativarValor(string codigo) => Valores.DefinirAtivo(codigo, ativo: false);

    /// <summary>Reativa um valor do dado do administrador.</summary>
    public Result ReativarValor(string codigo) => Valores.DefinirAtivo(codigo, ativo: true);

    /// <summary>
    /// Altera o nome, a descrição e o componente de exibição, que são a apresentação do dado e valem
    /// também no dado de sistema. Não tocam a proteção de dados, então não reiniciam o dado aprovado; o dado com
    /// ajuste recomendado ou devolvido volta a pendente, porque a decisão pode ter sido sobre qualquer campo. Os
    /// eixos têm a alteração própria, <see cref="AlterarDefinicao"/>.
    /// </summary>
    public Result AlterarDescritivo(string nome, string? descricao, CodigoInformado<ComponenteDeExibicao> componenteExibicao)
    {
        Result<(string Nome, string Descricao, ComponenteDeExibicao? Componente)> descritivo =
            ValidarDescritivo(nome, descricao, componenteExibicao);
        if (descritivo.IsFailure)
        {
            return Result.ValidationFailure(descritivo.Errors);
        }

        (Nome, Descricao, ComponenteExibicao) = descritivo.Value;
        Aprovacao.AoEditarItem(protecaoMudou: false);
        return Result.Success();
    }

    /// <summary>
    /// Altera os eixos do dado do administrador — domínio, cardinalidade, fonte dos valores, formato,
    /// escopo, ponto de resolução e proteção de dados — no subconjunto que o cadastro do tipo dele
    /// aceita: o declarado, todos; o derivado por regra, domínio (booleano ou categórico), escopo,
    /// ponto de resolução e proteção; o agregado, só ponto de resolução e proteção. Código, origem e
    /// vínculo não mudam (ADR-0136). As validações são as do cadastro (ADR-0125), mais a coerência do
    /// dado com os valores e as dependências que já tem. O dado não muda quando há recusa.
    /// </summary>
    public Result AlterarDefinicao(DefinicaoDoDado definicao, CatalogoDeDados catalogo)
    {
        ArgumentNullException.ThrowIfNull(definicao);
        ArgumentNullException.ThrowIfNull(catalogo);

        return SemeadoPeloSistema
            ? RedefinicaoDoDado.DoDadoDeSistema(this, definicao, catalogo)
            : RedefinicaoDoDado.DoAdministrador(this, definicao, catalogo);
    }

    /// <summary>A proteção de dados do dado: a classificação, a finalidade e a hipótese legal.</summary>
    public ProtecaoDeDados Protecao => new(ClassificacaoProtecao, FinalidadeTratamento, HipoteseLegal);

    internal void AplicarProtecao(ProtecaoDeDados protecao)
    {
        ClassificacaoProtecao = protecao.Classificacao;
        FinalidadeTratamento = protecao.Finalidade;
        HipoteseLegal = protecao.Hipotese;
    }

    /// <summary>Envia o dado pendente à proteção de dados, numa solicitação.</summary>
    public Result SolicitarAprovacaoDaProtecao(string ator, DateTimeOffset em) => Aprovacao.Solicitar(ator, em);

    /// <summary>A proteção de dados aprova a classificação, a finalidade e a hipótese legal do dado.</summary>
    public Result AprovarProtecao(string ator, DateTimeOffset em) => Aprovacao.Aprovar(ator, em);

    /// <summary>
    /// A proteção de dados recomenda o ajuste da proteção do dado e indica a classificação correta, que precisa
    /// respeitar o mínimo do domínio do dado.
    /// </summary>
    public Result RecomendarAjusteDaProtecao(ClassificacaoDeProtecao? recomendada, string? justificativa, string ator, DateTimeOffset em) =>
        TrocaDaProtecaoDoDado.Recomendar(this, recomendada, justificativa, ator, em);

    /// <summary>O Representante do controlador devolve o dado ao administrador para editar e pedir de novo, sem recomendar classificação, e explica o motivo.</summary>
    public Result DevolverProtecao(string? justificativa, string ator, DateTimeOffset em) => Aprovacao.Devolver(justificativa, ator, em);

    /// <summary>
    /// O administrador aceita a recomendação da proteção de dados: o dado passa à classificação
    /// recomendada e fica aprovado, sem nova solicitação, inclusive o dado de sistema e o semeado. O
    /// que depende do dado precisa continuar valendo; o ajuste já recusou a recomendação que a
    /// hipótese legal não admite.
    /// </summary>
    public Result AceitarRecomendacaoDaProtecao(string ator, DateTimeOffset em, CatalogoDeDados catalogo)
    {
        ArgumentNullException.ThrowIfNull(catalogo);

        return TrocaDaProtecaoDoDado.Aceitar(this, ator, em, catalogo);
    }

    /// <summary>
    /// O que o agregado deixa de ser quando o dado de membro passa a ser <paramref name="membro"/>:
    /// o domínio, a cardinalidade e a fonte que ele gravou são os inferidos do membro, e ele não
    /// protege menos nem resolve antes dele. Vazio quando o agregado continua valendo.
    /// </summary>
    public IReadOnlyList<FieldError> MotivosPelosQuaisDeixaDeAgregar(DadoCandidato membro, CatalogoDeDados catalogo)
    {
        ArgumentNullException.ThrowIfNull(membro);
        ArgumentNullException.ThrowIfNull(catalogo);

        return MotivosDoAgregado.PelosQuaisDeixaDeAgregar(this, membro, catalogo);
    }

    internal EixosDaDefinicao Eixos => new(
        Dominio, Cardinalidade, FonteValores, Formato, PontoResolucao, Escopo, ClassificacaoProtecao, FinalidadeTratamento, HipoteseLegal);

    internal void AplicarEixos(EixosDaDefinicao eixos)
    {
        Dominio = eixos.Dominio;
        Cardinalidade = eixos.Cardinalidade;
        FonteValores = eixos.FonteValores;
        Formato = eixos.Formato;
        PontoResolucao = eixos.PontoResolucao;
        Escopo = eixos.Escopo ?? Escopo;
        AplicarProtecao(new ProtecaoDeDados(eixos.Classificacao, eixos.Finalidade, eixos.Hipotese));
    }

    /// <summary>Reativa o dado do administrador, que volta a aceitar vínculos novos.</summary>
    public Result Reativar()
    {
        if (RecusaSeSistema() is { } recusa)
        {
            return Result.Failure(recusa);
        }

        if (Ativo)
        {
            return Result.Failure(new DomainError(DadoCandidatoErrorCodes.JaAtivo, "O dado já está ativo."));
        }

        Ativo = true;
        return Result.Success();
    }

    /// <summary>
    /// Desativa o dado do administrador: vínculos novos são recusados, os existentes continuam. O
    /// dado de sistema não é desativado.
    /// </summary>
    public Result Desativar()
    {
        if (RecusaSeSistema() is { } recusa)
        {
            return Result.Failure(recusa);
        }

        if (!Ativo)
        {
            return Result.Failure(new DomainError(DadoCandidatoErrorCodes.JaDesativado, "O dado já está desativado."));
        }

        Ativo = false;
        return Result.Success();
    }

    /// <summary>
    /// Adiciona um valor ao conjunto fechado de um categórico estático (ADR-0116).
    /// Só o agregado conhece o necessário para validar: que o próprio
    /// <see cref="Dominio"/> é <see cref="TipoDoDado.Opcao"/>, que o
    /// <paramref name="codigo"/> (normalizado por trim, comparação ordinal) não
    /// colide com um irmão já adicionado, e que a <paramref name="descricao"/> é
    /// obrigatória quando <see cref="Origem"/> é <see cref="OrigemDado.Declarado"/>. A
    /// <paramref name="orientacao"/>, opcional, é o que o candidato vê abaixo da opção.
    /// </summary>
    public Result AdicionarValorDominio(string codigo, string? descricao, int? ordem, bool ativo, string? orientacao = null) =>
        Valores.Adicionar(codigo, descricao, ordem, ativo, orientacao);

    /// <summary>
    /// Corrige a descrição e a orientação de um valor do dado do administrador, com as mesmas regras
    /// do acréscimo. O código do valor não muda: mudar o sentido de uma opção é acrescentar outro
    /// valor e desativar o antigo.
    /// </summary>
    public Result CorrigirValor(string codigo, string? descricao, string? orientacao) =>
        Valores.Corrigir(codigo, descricao, orientacao);

    /// <summary>
    /// Reordena os valores do dado do administrador pela lista completa de códigos — ativos e
    /// desativados —, na ordem em que passam a aparecer. A lista que deixa um valor de fora, repete
    /// um código ou cita um código que o dado não tem é recusada inteira, e as três faltas acumulam.
    /// A lista ausente ou nula é recusada como obrigatória; só a lista vazia declara "nenhum código".
    /// </summary>
    public Result ReordenarValores(IReadOnlyList<string>? codigosEmOrdem) => Valores.Reordenar(codigosEmOrdem);

    /// <summary>
    /// Recusa a lista de códigos ausente ou nula como obrigatória, sem precisar do dado: é a mesma
    /// conferência de <see cref="ReordenarValores"/>, para o pedido ser recusado antes de buscá-lo.
    /// </summary>
    public static Result ConferirPresencaDaOrdemDosValores(IReadOnlyList<string>? codigosEmOrdem) =>
        ConferenciaDosValoresDoDado.RecusaDaOrdemAusente(codigosEmOrdem) is { } ausente
            ? Result.ValidationFailure([ausente])
            : Result.Success();

    private ValoresDoDominioDoDado Valores => new(this, _valoresDominioDeclarados);

    private DomainError? RecusaSeSistema() => SemeadoPeloSistema ? RedefinicaoDoDadoDeSistema.RecusaDaDefinicao : null;

}
