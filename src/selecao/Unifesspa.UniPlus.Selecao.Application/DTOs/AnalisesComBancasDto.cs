namespace Unifesspa.UniPlus.Selecao.Application.DTOs;

using System.Text.Json.Serialization;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.DTOs.IndicacaoDaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>
/// Todas as análises com bancas da fase e das etapas dela, recebam ou não pessoas convocadas em chamada, só das unidades em que quem
/// consulta tem a permissão.
/// </summary>
/// <param name="Analises">As análises da fase e, em seguida, as de cada etapa dela.</param>
public sealed record AnalisesComBancasDto(IReadOnlyList<AnaliseComBancasDto> Analises);

/// <summary>Uma análise e as bancas que a fazem: cada pessoa vai a uma só delas.</summary>
/// <param name="PodeAlterar">
/// Se quem consulta pode definir o modo desta análise e mudar o cadastro das bancas dela; não vale como decisão, porque cada mudança confere
/// o acesso de novo.
/// </param>
/// <param name="BancaDeclaradaId">A primeira banca que o edital declara para a análise, que a identifica nas demais rotas.</param>
/// <param name="EtapaId">A etapa em que a análise acontece; nula quando ela acontece na própria fase.</param>
/// <param name="Rotulo">O nome do tipo de banca como o edital o publicou.</param>
/// <param name="Tipo">O tipo das bancas da análise.</param>
/// <param name="Modalidades">Os códigos das modalidades que as bancas atendem; vazia quando o edital não as declara.</param>
/// <param name="Bancas">As bancas da análise: as do edital, na ordem dele, e depois as que a unidade cadastrou, inclusive as encerradas.</param>
/// <param name="FormaDeEncaminhamento">
/// O modo de distribuição das pessoas que vale agora; nulo na análise que não o tem: a que não recebe pessoas convocadas em chamada.
/// </param>
public sealed record AnaliseComBancasDto(
    bool PodeAlterar,
    Guid BancaDeclaradaId,
    Guid? EtapaId,
    string Rotulo,
    CodigoComRotulo<TipoDeBanca> Tipo,
    IReadOnlyList<string> Modalidades,
    IReadOnlyList<BancaDaAnaliseDto> Bancas,
    FormaDeEncaminhamentoDaAnaliseDto? FormaDeEncaminhamento)
{
    /// <summary>A unidade que cuida das bancas da análise: a que a etapa declara ou, sem ela, a da fase.</summary>
    public required UnidadeQueCuidaDasBancasDto Unidade { get; init; }

    /// <summary>
    /// As modalidades que as bancas atendem, com o nome que o edital lhes dá, na ordem de <c>modalidades</c>; vazia quando o edital não as
    /// declara.
    /// </summary>
    [JsonRequired]
    public IReadOnlyList<ModalidadeNaAnaliseDto> ModalidadesAtendidas { get; init; } = [];

    /// <summary>
    /// Se as modalidades das bancas cobrem todas as que o processo oferta. Falso não quer dizer que as bancas atendem só algumas: quando
    /// <c>modalidades</c> está vazia, o edital não as declara e o sistema não restringe quem elas atendem.
    /// </summary>
    [JsonRequired]
    public bool AtendeTodasAsModalidades { get; init; }

    /// <summary>Se a fase da análise é organizada em chamadas; é quando cada período de trabalho das bancas diz o número da chamada.</summary>
    [JsonRequired]
    public bool FaseOrganizadaEmChamadas { get; init; }

    /// <summary>
    /// Os códigos das categorias de documento que as bancas atendem; vazia quando atendem todas, e sempre vazia na análise de etapa.
    /// </summary>
    [JsonRequired]
    public IReadOnlyList<string> Categorias { get; init; } = [];

    /// <summary>
    /// A regra de recurso da fase, como o edital a publicou. Nula quando a fase não admite recurso ou quando a análise é cuidada por
    /// unidade diferente da unidade da fase.
    /// </summary>
    [JsonRequired]
    public ParametrosRegraPrazoRecursoDto? RegraDeRecursoDaFase { get; init; }

    /// <summary>As regras de recurso da etapa, como o edital as publicou; vazia na análise da própria fase e na etapa sem recurso.</summary>
    [JsonRequired]
    public IReadOnlyList<RegraDeRecursoDaEtapaDto> RegrasDeRecursoDaEtapa { get; init; } = [];

    /// <summary>O nome da fase, como o edital o publicou.</summary>
    public required string NomeDaFase { get; init; }

    /// <summary>O nome da etapa, como o edital o publicou; nulo quando a análise é da própria fase.</summary>
    public required string? NomeDaEtapa { get; init; }

    /// <summary>
    /// O início do período do cronograma em que as bancas da análise trabalham: o da etapa ou, sem ele, o da fase. Nulo quando nenhuma
    /// das duas o declara.
    /// </summary>
    public required DateTimeOffset? InicioDoPeriodo { get; init; }

    /// <summary>O término do período do cronograma, pela mesma regra do início; nulo quando nada o limita.</summary>
    public required DateTimeOffset? FimDoPeriodo { get; init; }

    /// <summary>Se as bancas da análise julgam recurso, conforme o tipo de banca que o edital publicou.</summary>
    public required bool JulgaRecurso { get; init; }

    /// <summary>Se a unidade pode cadastrar outra banca nesta análise.</summary>
    public required bool AceitaOutraBanca { get; init; }

    /// <summary>
    /// Se o tipo de banca pede duas ou mais bancas e a fase ou etapa tem só uma aberta desse tipo, contando as do edital e as cadastradas.
    /// É só aviso, e não impede nada.
    /// </summary>
    public required bool FaltaSegundaBanca { get; init; }

    /// <summary>Se alguma banca da análise recebe as pessoas em entrevista, e por isso a unidade informa os parâmetros da entrevista.</summary>
    public required bool TemEntrevista { get; init; }

    /// <summary>Quantos minutos dura cada entrevista da análise; nulo enquanto a unidade não informou.</summary>
    public required int? DuracaoDaEntrevistaEmMinutos { get; init; }

    /// <summary>Quantos minutos se espera pela pessoa candidata antes de indicar a falta; nulo quando a unidade não definiu.</summary>
    [JsonRequired]
    public int? ToleranciaDeAtrasoDaPessoaCandidataEmMinutos { get; init; }

    /// <summary>
    /// Quantos minutos se espera pela banca antes de se poder remarcar a entrevista; nulo quando a unidade não definiu.
    /// </summary>
    [JsonRequired]
    public int? ToleranciaDeAtrasoDaBancaEmMinutos { get; init; }

    /// <summary>
    /// O tempo mínimo entre o aviso e a nova entrevista, em horas seguidas, inclusive à noite e no fim de semana; nulo quando a
    /// unidade não informou, e então nenhuma antecedência é exigida.
    /// </summary>
    [JsonRequired]
    public int? AntecedenciaMinimaDeAvisoEmHoras { get; init; }

    /// <summary>A escolha sobre a gravação da discussão; nula quando não definida.</summary>
    [JsonRequired]
    public bool? DiscussaoGravada { get; init; }

    /// <summary>O valor a enviar no <c>If-Match</c> ao definir os parâmetros da entrevista; <c>"0"</c> enquanto a unidade não os informou.</summary>
    public required string EtagDosParametrosDaEntrevista { get; init; }

    /// <summary>A lista de conferência que vale para a análise; nula quando não há uma só lista para todas as bancas dela.</summary>
    [JsonRequired]
    public ListaDeConferenciaDaAnaliseDto? ListaDeConferencia { get; init; }

    /// <summary>O valor a enviar no <c>If-Match</c> ao escolher a lista de conferência; <c>"0"</c> enquanto a unidade não escolheu.</summary>
    [JsonRequired]
    public string EtagDaListaDeConferencia { get; init; } = string.Empty;

    /// <summary>
    /// O aviso de que a análise está sem lista ou de que as bancas dela têm listas diferentes no edital; nulo quando há lista e, na
    /// análise de recurso, em que a escolha é opcional, quando nenhuma banca tem lista.
    /// </summary>
    [JsonRequired]
    public string? AvisoDaListaDeConferencia { get; init; }
}

/// <summary>Uma regra de recurso da etapa.</summary>
/// <param name="AtoCodigo">O tipo do ato que publica o resultado de cuja divulgação o prazo do recurso conta.</param>
/// <param name="Parametros">Os prazos e as condições do recurso.</param>
public sealed record RegraDeRecursoDaEtapaDto(string AtoCodigo, ParametrosRegraPrazoRecursoDto Parametros);

/// <summary>Uma banca da análise.</summary>
/// <param name="BancaId">A banca que o edital declara ou que a unidade cadastrou.</param>
/// <param name="Numero">A posição da banca entre as da mesma análise, a partir de 1.</param>
/// <param name="ProntaParaReceber">
/// Se a banca tem agora a composição que o edital em vigor exige. É só aviso: a indicação confere de novo, pelo edital que a chamada segue.
/// </param>
/// <param name="Integrantes">
/// Quem está em exercício agora: a presidência, a vice-presidência, se houver, e os demais, em ordem alfabética; vazia quando a banca não
/// tem ninguém designado.
/// </param>
public sealed record BancaDaAnaliseDto(Guid BancaId, int Numero, bool ProntaParaReceber, IReadOnlyList<IntegranteDaBancaDto> Integrantes)
{
    /// <summary>
    /// Como o edital declara que a banca é composta e delibera; na banca cadastrada, a da banca de origem. Nula quando o edital não declara.
    /// </summary>
    public required RegraDeDeliberacaoDto? RegraDeDeliberacao { get; init; }

    /// <summary>
    /// O que o edital declara que acontece com a pessoa ausente; na banca cadastrada, o da banca de origem. Nulo quando o edital não declara.
    /// </summary>
    public required CodigoComRotulo<ConsequenciaDoDescumprimento>? ConsequenciaDaAusencia { get; init; }

    /// <summary>Se o recurso que a banca julga termina na primeira instância, conforme o tipo de banca que o edital publicou.</summary>
    public required bool EncerraRecursoNaPrimeiraInstancia { get; init; }

    /// <summary>
    /// Se quem avaliou fica impedido de julgar o recurso; na banca cadastrada, o da banca de origem. Nulo quando o edital não declara.
    /// </summary>
    public required bool? ImpedeQuemAvaliouDeJulgarORecurso { get; init; }

    /// <summary>O nome que a unidade deu à banca; nulo na banca do edital que ainda não o recebeu.</summary>
    public required string? Nome { get; init; }

    /// <summary>O local guardado no cadastro da banca, que vale sobre o do edital; nulo quando a unidade não o informou.</summary>
    public required string? Local { get; init; }

    /// <summary>
    /// O local da sessão que o edital declara para a banca, que vale enquanto a unidade não informa outro; na banca cadastrada, o da banca
    /// de origem. Nulo quando o edital não declara local.
    /// </summary>
    public required string? LocalDoEdital { get; init; }

    /// <summary>Os períodos em que a banca trabalha, em ordem de início; vazia quando a unidade não informou nenhum.</summary>
    public required IReadOnlyList<PeriodoDeTrabalhoDaBancaDto> PeriodosDeTrabalho { get; init; }

    /// <summary>Se a banca ainda trabalha ou a unidade a encerrou.</summary>
    public required CodigoComRotulo<SituacaoDoFuncionamentoDaBanca> Situacao { get; init; }

    /// <summary>A banca do edital ao lado da qual a unidade cadastrou esta; nulo na banca que o próprio edital declara.</summary>
    public required Guid? BancaDeOrigemId { get; init; }

    /// <summary>O valor a enviar no <c>If-Match</c> ao mudar o cadastro desta banca; <c>"0"</c> enquanto a unidade não mudou nada nela.</summary>
    public required string Etag { get; init; }
}

/// <summary>Quem está em exercício na banca.</summary>
/// <param name="Nome">O nome gravado na designação; nulo quando não foi informado.</param>
/// <param name="Funcao">A função exercida agora; a consulta da composição traz a função designada.</param>
public sealed record IntegranteDaBancaDto(string? Nome, CodigoComRotulo<FuncaoNaBanca> Funcao);

/// <summary>Um período em que a banca trabalha.</summary>
/// <param name="NumeroDaChamada">A chamada em que a banca trabalha no período; nulo em fase sem chamadas.</param>
/// <param name="IniciaEm">O início do período.</param>
/// <param name="TerminaEm">O término do período, que não entra nele.</param>
public sealed record PeriodoDeTrabalhoDaBancaDto(int? NumeroDaChamada, DateTimeOffset IniciaEm, DateTimeOffset TerminaEm);

/// <summary>O modo de distribuição das pessoas que vale agora para uma análise da lista.</summary>
/// <param name="Forma">O modo que vale; manual enquanto a unidade não definir.</param>
/// <param name="Definida">Se a unidade já definiu o modo.</param>
/// <param name="Etag">O valor a enviar no <c>If-Match</c> ao definir o modo desta análise.</param>
/// <param name="Aviso">O que acontece enquanto a unidade não define o modo; nulo quando ela já definiu.</param>
public sealed record FormaDeEncaminhamentoDaAnaliseDto(
    CodigoComRotulo<FormaDeEncaminhamento> Forma, bool Definida, string Etag, string? Aviso);
